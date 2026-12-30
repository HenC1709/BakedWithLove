import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { PublicMenu } from '../../src/models/public-menu'
import { watchPublicMenu, type MenuState } from '../../src/services/menu-coordinator'
import { menuCard, menuGroups, readPublicMenu } from '../../src/services/public-menu'

const photoId = 'b7b66e94-29ef-4123-aacd-a2e8aaae78ea'
const menu: PublicMenu = {
  revisionId: '30216507-51ca-4bb5-b0ef-c791bfe49b43',
  sequence: 7,
  asOf: '2026-12-15T16:29:55.1234567Z',
  service: {
    timeZone: 'America/Bogota', localDate: '2026-12-15', isOpen: true,
    activeSlot: 'morning', nextChangeAt: '2026-12-15T16:30:00Z',
    today: {
      isExceptional: false, opens: '08:00', closes: '19:00',
      middayStarts: '11:30', afternoonStarts: '15:00',
    },
    weeklyHours: [
      { weekday: 0, opens: '09:00', closes: '18:00' },
      { weekday: 1, opens: null, closes: null },
      { weekday: 2, opens: '08:00', closes: '19:00' },
      { weekday: 3, opens: '08:00', closes: '19:00' },
      { weekday: 4, opens: '08:00', closes: '19:00' },
      { weekday: 5, opens: '08:00', closes: '20:00' },
      { weekday: 6, opens: '08:00', closes: '20:00' },
    ],
  },
  categories: [{ id: 'lunch', name: 'Almuerzos gourmet' }, { id: 'drinks', name: 'Bebidas' }],
  products: [
    {
      id: 'aaaa0000-0000-0000-0000-000000000001', name: 'Té', description: 'Té frío',
      category: 'drinks', priceCop: 0, slots: ['morning', 'midday'], availability: 'soldOut',
      photo: {
        id: photoId, alt: 'Té con hielo', thumbnailUrl: `/api/photos/${photoId}/thumbnail`,
        fullUrl: `/api/photos/${photoId}/full`,
      },
      vegan: false, ingredients: 'Té y hielo',
    },
    {
      id: 'bbbb0000-0000-0000-0000-000000000002', name: 'Sopa', description: 'Sopa del día',
      category: 'lunch', priceCop: 12000, slots: ['midday'], availability: 'available', photo: null,
    },
  ],
}

function respond(body: unknown, status = 200) {
  const request = vi.fn<typeof fetch>().mockResolvedValue(Response.json(body, { status }))
  vi.stubGlobal('fetch', request)
  return request
}

afterEach(() => vi.unstubAllGlobals())

describe('Lectura de la carta pública', () => {
  it('conserva la instantánea y filtra por asignaciones sin reclasificar ni duplicar fichas', async () => {
    const request = respond(menu)
    const result = await readPublicMenu()
    expect(result).toStrictEqual(menu)
    const [tea, soup] = result.products
    expect(menuGroups(result)).toEqual([{ ...menu.categories[1], products: [tea] }])
    expect(menuGroups(result, 'midday')).toEqual([
      { ...menu.categories[0], products: [soup] },
      { ...menu.categories[1], products: [tea] },
    ])
    expect(menuGroups(result, 'midday')[1].products[0]).toBe(tea)
    expect(menuGroups(result, 'afternoon')).toEqual([])
    expect(menuGroups(result, null).flatMap(group => group.products)).toEqual([soup, tea])
    expect(menuCard(tea)).toMatchObject({
      id: tea.id, priceCop: 0, availability: 'soldOut', vegan: false, photo: tea.photo?.thumbnailUrl,
    })
    expect(menuCard(soup)).not.toHaveProperty('photo')
    expect(menuCard(soup)).not.toHaveProperty('vegan')
    expect(request).toHaveBeenCalledExactlyOnceWith('/api/menu', { credentials: 'omit', signal: undefined })
  })

  it('mantiene el orden editorial dentro de la categoría sin ordenar por nombre o precio', async () => {
    const [tea, soup] = menu.products
    const juice = {
      ...tea, id: 'cccc0000-0000-0000-0000-000000000003', name: 'Zumo', photo: null, priceCop: 500,
    }
    respond({ ...menu, products: [juice, soup, tea] })
    const groups = menuGroups(await readPublicMenu(), 'midday')
    expect(groups[1].products).toEqual([juice, tea])
  })

  it('respeta el cierre excepcional del servidor y permite consultar todas las franjas', async () => {
    respond({ ...menu, service: {
      ...menu.service, isOpen: false, activeSlot: null, nextChangeAt: '2026-12-16T05:00:00Z',
      today: { isExceptional: true, opens: null, closes: null, middayStarts: null, afternoonStarts: null },
    } })
    const result = await readPublicMenu()
    expect(result.service.activeSlot).toBeNull()
    expect(menuGroups(result)).toHaveLength(2)
    expect(menuGroups(result, 'morning')[0].products[0].availability).toBe('soldOut')
  })

  it('distingue una selección vacía válida de la indisponibilidad', async () => {
    respond({ ...menu, categories: [], products: [] })
    expect(menuGroups(await readPublicMenu())).toEqual([])
  })

  it.each([400, 503])('propaga HTTP %i sin reintento ni sustitución', async status => {
    const request = respond({ status, code: status === 503 ? 'publication_unavailable' : 'invalid_request' }, status)
    await expect(readPublicMenu()).rejects.toThrow(`HTTP ${status}`)
    expect(request).toHaveBeenCalledOnce()
  })

  it('conserva el error de transporte', async () => {
    const error = new TypeError('Sin conexión')
    vi.stubGlobal('fetch', vi.fn<typeof fetch>().mockRejectedValue(error))
    await expect(readPublicMenu()).rejects.toBe(error)
  })

  it('permite cancelar la lectura en curso', async () => {
    const controller = new AbortController()
    vi.stubGlobal('fetch', vi.fn<typeof fetch>((_, options) => new Promise<Response>((_, reject) => {
      const signal = options?.signal
      signal?.addEventListener('abort', () => reject(signal.reason), { once: true })
    })))
    const pending = readPublicMenu(controller.signal)
    controller.abort()
    await expect(pending).rejects.toBe(controller.signal.reason)
  })

  it('rechaza una página HTML recibida con estado 200', async () => {
    vi.stubGlobal('fetch', vi.fn<typeof fetch>().mockResolvedValue(new Response('<html>')))
    await expect(readPublicMenu()).rejects.toBeInstanceOf(SyntaxError)
  })

  it.each([
    { sequence: Number.MAX_SAFE_INTEGER + 1 },
    { revisionId: 'r7' },
    { asOf: '2026-12-15' },
    { service: { ...menu.service, activeSlot: null } },
    { service: { ...menu.service, weeklyHours: [] } },
    { categories: [menu.categories[0]] },
    { products: [...menu.products, menu.products[0]] },
  ])('rechaza una instantánea incoherente %#', async patch => {
    respond({ ...menu, ...patch })
    await expect(readPublicMenu()).rejects.toThrow(TypeError)
  })

  it.each([
    { slots: [] }, { slots: ['morning', 'morning'] }, { slots: ['night'] },
    { category: 'other' }, { availability: 'unknown' }, { priceCop: null },
    { photo: undefined }, { photo: { ...menu.products[0].photo, thumbnailUrl: '/otra' } },
    { vegan: null }, { allergens: false },
  ])('rechaza la respuesta completa ante una ficha incompatible %#', async patch => {
    respond({ ...menu, products: [{ ...menu.products[0], ...patch }, menu.products[1]] })
    await expect(readPublicMenu()).rejects.toThrow(TypeError)
  })
})

describe('Actualización por cambio de servicio', () => {
  beforeEach(() => {
    vi.useFakeTimers()
    vi.stubGlobal('document', Object.assign(new EventTarget(), { hidden: false }))
  })
  afterEach(() => { vi.useRealTimers() })

  it.each([
    { sequence: 6, asOf: '2026-12-15T16:30:01Z' },
    { asOf: '2026-12-15T16:29:55Z' },
    { asOf: '2026-12-15T16:29:55.1234566Z' },
    { asOf: '2026-12-15T16:30:00Z', revisionId: menu.products[0].id },
  ])('descarta una respuesta anterior o incompatible %#', async patch => {
    const request = respond({ ...menu, ...patch }).mockResolvedValueOnce(Response.json(menu))
    const accept = vi.fn<(state: MenuState) => void>()
    const { stop } = watchPublicMenu(accept)
    await vi.advanceTimersByTimeAsync(5000)
    expect(request).toHaveBeenCalledTimes(2)
    expect(accept).toHaveBeenLastCalledWith(expect.objectContaining({
      lastAccepted: menu, acceptedAt: 0, outcome: 'discarded',
    }))
    stop()
  })

  it('admite una nueva publicación aunque el reloj retroceda', async () => {
    const next = { ...menu, sequence: 8, revisionId: menu.products[0].id, asOf: '2026-12-15T16:29:54Z' }
    respond(next).mockResolvedValueOnce(Response.json(menu))
    const accept = vi.fn()
    const { stop } = watchPublicMenu(accept)
    await vi.advanceTimersByTimeAsync(5000)
    expect(accept).toHaveBeenLastCalledWith(expect.objectContaining({ lastAccepted: next, outcome: 'accepted' }))
    stop()
  })

  it('al desmontar cancela el cambio pendiente sin lanzar otra consulta', async () => {
    const request = respond(menu)
    const { stop } = watchPublicMenu(vi.fn())
    await vi.advanceTimersByTimeAsync(0)
    expect(vi.getTimerCount()).toBe(1)
    request.mockClear()
    stop()
    await vi.advanceTimersByTimeAsync(60000)
    expect(request).not.toHaveBeenCalled()
  })

  it.each([true, false])('ignora éxito o fallo tardío tras desmontar, éxito %s', async success => {
    let resolve!: (value: Response) => void
    let reject!: (error: Error) => void
    const late = new Promise<Response>((ok, fail) => { resolve = ok; reject = fail })
    const request = respond({ ...menu, sequence: 8 }).mockReturnValueOnce(late)
    const accept = vi.fn()
    const { stop: cancel } = watchPublicMenu(accept)
    await vi.advanceTimersByTimeAsync(0)
    cancel()
    expect(request.mock.calls[0][1]?.signal?.aborted).toBe(true)
    const { stop } = watchPublicMenu(accept)
    await vi.advanceTimersByTimeAsync(0)
    expect(accept).toHaveBeenLastCalledWith(expect.objectContaining({ lastAccepted: { ...menu, sequence: 8 } }))
    accept.mockClear()
    if (success) resolve(Response.json(menu))
    else reject(new Error('Transporte interrumpido'))
    await vi.advanceTimersByTimeAsync(0)
    expect(accept).not.toHaveBeenCalled()
    stop()
  })
})
