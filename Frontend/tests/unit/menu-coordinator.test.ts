import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { watchPublicMenu, type MenuState } from '../../src/services/menu-coordinator'
import { midday, morning } from '../menu-api'

const tick = (ms = 0) => vi.advanceTimersByTimeAsync(ms)
const minute = { ...morning, asOf: '2026-12-15T16:29:00Z' }

function pending() {
  let finish!: (response: Response) => void
  const promise = new Promise<Response>(resolve => { finish = resolve })
  return { promise, finish }
}

function setup(hidden = false) {
  const page = Object.assign(new EventTarget(), { hidden })
  vi.stubGlobal('document', page)
  const fetch = vi.fn<typeof globalThis.fetch>(() => Promise.resolve(Response.json(midday)))
  vi.stubGlobal('fetch', fetch)
  const events: MenuState[] = []
  const { stop, retry } = watchPublicMenu(state => events.push(state))
  return {
    fetch, retry, stop, events,
    state: () => events[events.length - 1],
    visibility(hidden: boolean) {
      page.hidden = hidden
      page.dispatchEvent(new Event('visibilitychange'))
    },
  }
}

beforeEach(() => { vi.useFakeTimers() })
afterEach(() => {
  vi.restoreAllMocks()
  vi.unstubAllGlobals()
  vi.useRealTimers()
})

describe('Coordinación de la carta', () => {
  it('une el minuto y el cambio de servicio y absorbe reintentos durante la lectura', async () => {
    const { fetch, state, retry } = setup()
    const change = pending()
    fetch.mockResolvedValueOnce(Response.json(minute)).mockReturnValueOnce(change.promise)
    await tick(59_999)
    expect(fetch).toHaveBeenCalledOnce()
    expect(state()).toMatchObject({ usable: true, serviceKnown: true, pending: false })
    await tick(1)
    retry()
    retry()
    expect(fetch).toHaveBeenCalledTimes(2)
    expect(state()).toMatchObject({ usable: true, serviceKnown: false, pending: true })
    expect(vi.getTimerCount()).toBe(1)
    change.finish(Response.json(midday))
    await tick()
    expect(state()).toMatchObject({ lastAccepted: midday, serviceKnown: true, acceptedAt: 60_000 })
    await tick(60_000)
    expect(fetch).toHaveBeenCalledTimes(3)
    expect(state().outcome).toBe('discarded')
    await tick(60_000)
    expect(fetch).toHaveBeenCalledTimes(4)
  })

  it('mantiene una sola lectura al vencer el servicio mientras espera un reintento', async () => {
    const { fetch, retry, state } = setup()
    const slow = pending()
    fetch.mockResolvedValueOnce(Response.json(morning)).mockReturnValueOnce(slow.promise)
    await tick(4000)
    retry()
    retry()
    await tick(1000)
    expect(state()).toMatchObject({ serviceKnown: false, pending: true, lastAccepted: morning })
    slow.finish(Response.json(midday))
    await tick()
    expect(fetch).toHaveBeenCalledTimes(2)
    expect(state()).toMatchObject({ serviceKnown: true, lastAccepted: midday })
  })

  it('una referencia ya vencida no produce un bucle y admite más precisión que 1 ms', async () => {
    const { fetch, state } = setup()
    const expired = { ...morning, asOf: morning.service.nextChangeAt }
    fetch.mockResolvedValueOnce(Response.json(expired))
      .mockResolvedValueOnce(Response.json({ ...midday, asOf: '2026-12-15T16:30:00.0000001Z' }))
    await tick(59_999)
    expect(fetch).toHaveBeenCalledOnce()
    expect(state()).toMatchObject({ usable: true, serviceKnown: false })
    await tick(1)
    expect(state()).toMatchObject({ serviceKnown: true, acceptedAt: 60_000 })
  })

  it('permanece inactivo al ocultarse y descarta una continuación previa al regreso', async () => {
    const { visibility, fetch, retry, state, stop, events } = setup(true)
    const slow = pending()
    fetch.mockReturnValueOnce(slow.promise)
    retry()
    await tick(60_000)
    expect(fetch).not.toHaveBeenCalled()
    visibility(false)
    visibility(false)
    expect(fetch).toHaveBeenCalledOnce()
    visibility(true)
    expect(fetch.mock.calls[0][1]?.signal?.reason).toBe('hidden')
    expect(state()).toMatchObject({ pending: false, outcome: undefined })
    expect(vi.getTimerCount()).toBe(0)
    visibility(false)
    await tick()
    expect(state().lastAccepted).toEqual(midday)
    const count = events.length
    slow.finish(Response.json({ ...midday, sequence: 999 }))
    await tick()
    stop()
    visibility(true)
    visibility(false)
    retry()
    await tick(60_000)
    expect(events).toHaveLength(count)
    expect(fetch).toHaveBeenCalledTimes(2)
    expect(vi.getTimerCount()).toBe(0)
  })

  it('reevalúa los dos vencimientos antes de recibir la lectura del regreso', async () => {
    const { visibility, fetch, state } = setup()
    fetch.mockResolvedValueOnce(Response.json(morning))
    await tick()
    visibility(true)
    await tick(300_000)
    expect(fetch).toHaveBeenCalledOnce()
    visibility(false)
    expect(state()).toMatchObject({ pending: true, usable: false, serviceKnown: false, acceptedAt: 0 })
    await tick()
    expect(state()).toMatchObject({ pending: false, usable: true, serviceKnown: true, acceptedAt: 300_000 })
  })

  it('la limpieza entre dos montajes invalida el arranque y el desmontaje cancela el transporte', async () => {
    const { fetch, stop, events } = setup()
    stop()
    fetch.mockReturnValueOnce(pending().promise)
    const mounted = watchPublicMenu(vi.fn())
    await tick()
    expect(events).toHaveLength(0)
    expect(fetch).toHaveBeenCalledOnce()
    mounted.stop()
    expect(fetch.mock.calls[0][1]?.signal?.reason).toBe('unmounted')
    expect(vi.getTimerCount()).toBe(0)
  })
})

describe('Límites de tiempo y recuperación', () => {
  it('acepta antes del límite y conserva cinco minutos desde la aceptación, incluso con una consulta en curso', async () => {
    const { fetch, state, retry } = setup()
    const first = pending()
    fetch.mockReturnValueOnce(first.promise)
    await tick(14_999)
    first.finish(Response.json(midday))
    await tick()
    expect(state()).toMatchObject({ acceptedAt: 14_999, outcome: 'accepted' })
    fetch.mockRejectedValueOnce(new TypeError('Transporte'))
    await tick(45_001)
    expect(state()).toMatchObject({ lastAccepted: midday, usable: true, outcome: 'transport' })
    await tick(250_000)
    expect(state()).toMatchObject({ acceptedAt: 14_999, outcome: 'discarded', usable: true })
    const update = pending()
    fetch.mockReturnValueOnce(update.promise)
    retry()
    await tick(4998)
    expect(state().usable).toBe(true)
    await tick(1)
    expect(state()).toMatchObject({ pending: true, usable: false, acceptedAt: 14_999 })
    update.finish(Response.json({ ...midday, sequence: 10 }))
    await tick()
    expect(state()).toMatchObject({ pending: false, usable: true, acceptedAt: 314_999 })
  })

  it('incluye la lectura del cuerpo en el plazo e ignora el JSON tardío después de recuperar', async () => {
    const { fetch, state, retry } = setup()
    const response = Response.json({})
    const body = pending()
    vi.spyOn(response, 'json').mockImplementation(async () => (await body.promise).json())
    fetch.mockResolvedValueOnce(response)
    await tick(14_999)
    expect(state().pending).toBe(true)
    await tick(1)
    expect(fetch.mock.calls[0][1]?.signal?.reason).toBe('timeout')
    expect(state()).toMatchObject({ pending: false, outcome: 'timeout' })
    retry()
    await tick()
    body.finish(Response.json({ ...midday, sequence: 100 }))
    await tick()
    expect(state()).toMatchObject({ lastAccepted: midday, outcome: 'accepted' })
  })

  it('un resultado en el límite no gana aunque el temporizador siga en cola', async () => {
    const { state, fetch } = setup()
    const now = vi.spyOn(performance, 'now').mockReturnValue(0)
    fetch.mockImplementationOnce(async () => {
      now.mockReturnValue(15_000)
      return Response.json(midday)
    })
    await tick()
    expect(state()).toMatchObject({ pending: false, outcome: 'timeout', usable: false })
  })

  it('clasifica fallos persistentes, mantiene el periodo y se recupera sin reintentos extra', async () => {
    const { state, fetch } = setup()
    fetch.mockResolvedValueOnce(Response.json({}, { status: 503 }))
      .mockResolvedValueOnce(Response.json({ products: [] }))
      .mockResolvedValueOnce(new Response('<html>'))
      .mockRejectedValueOnce(new TypeError('Transporte'))
    for (const outcome of ['http', 'invalid', 'invalid', 'transport']) {
      await tick(59_999)
      expect(state()).toMatchObject({ outcome, pending: false, usable: false })
      await tick(1)
    }
    expect(fetch).toHaveBeenCalledTimes(5)
    expect(state()).toMatchObject({ outcome: 'accepted', pending: false, usable: true })
  })
})
