import { afterEach, beforeEach, expect, it, vi } from 'vitest'
import { can, canPresent, type SessionState } from '../../src/services/admin-session'

const credentials = { userName: 'fixture', password: 'synthetic-only' }
const send = vi.fn<typeof fetch>()
const session = (permissions = ['edit', 'publish'], userId = 'one') => Response.json({ userId, permissions })
const token = (requestToken = 'first') => Response.json({ requestToken })
const closed = () => new Response(null, { status: 204 })
function error(status: number, code: string, headers?: Record<string, string>) {
  return Response.json({ status, code, title: 'Test' }, {
    status, headers: { 'Content-Type': 'application/problem+json', ...headers },
  })
}
const absent = () => error(401, 'unauthenticated')
const unavailable = () => error(503, 'authentication_unavailable')
const posts = () => send.mock.calls.filter(([, init]) => init?.method === 'POST')
function respond(...responses: Response[]) {
  for (const response of responses) send.mockResolvedValueOnce(response)
}
function hold() {
  let finish!: (response: Response) => void
  const pending = new Promise<Response>(resolve => { finish = resolve })
  send.mockReturnValueOnce(pending)
  return finish
}

let admin: typeof import('../../src/services/admin-session').adminSession
const state = () => admin.snapshot()
const events: SessionState[] = []
const observe = () => admin.subscribe(() => events.push(state()))
const tick = () => vi.advanceTimersByTimeAsync(0)
async function enter(authenticated = false) {
  respond(authenticated ? session() : absent())
  await admin.check()
}

beforeEach(async () => {
  vi.resetModules()
  vi.useFakeTimers()
  vi.stubGlobal('location', { protocol: 'https:' })
  send.mockReset()
  vi.stubGlobal('fetch', send)
  events.length = 0
  admin = (await import('../../src/services/admin-session')).adminSession
})

afterEach(() => {
  vi.unstubAllGlobals()
  vi.useRealTimers()
})

it('comparte la comprobación de entrada y descarta el montaje limpiado antes de iniciar la lectura', async () => {
  expect(state().phase).toBe('unchecked')
  const unsubscribe = observe()
  void admin.check()
  unsubscribe()
  observe()
  respond(session())
  const check = admin.check()
  expect(admin.check()).toBe(check)
  expect(canPresent(state())).toBe(false)
  await admin.login(credentials)
  await check
  expect(send).toHaveBeenCalledTimes(1)
  expect(events.map(e => e.phase)).toEqual(['checking', 'checking', 'authenticated'])
})

it('conserva todas las combinaciones independientes y exige edición y publicación para restaurar', async () => {
  const permissions = ['edit', 'publish', 'availability'] as const
  for (let mask = 0; mask < 8; mask++) {
    const granted = permissions.filter((_, i) => mask & (1 << i))
    respond(session(granted))
    await admin.check()
    expect(canPresent(state())).toBe(true)
    for (const p of permissions) expect(can(state(), p)).toBe(granted.includes(p))
    expect(can(state(), 'restore')).toBe(granted.includes('edit') && granted.includes('publish'))
  }
})

it('renueva el token tras cada cambio de identidad sin compartir secretos ni usar almacenamiento', async () => {
  const storage = { getItem: vi.fn(), setItem: vi.fn(), removeItem: vi.fn(), clear: vi.fn() }
  vi.stubGlobal('localStorage', storage)
  vi.stubGlobal('sessionStorage', storage)
  observe()
  await enter()
  respond(token('anon-token'), session(), token('signed-token'), closed(), token('new-token'), absent())
  const first = admin.login(credentials)
  expect(state().phase).toBe('authenticating')
  await admin.login(credentials)
  await admin.logout()
  expect(admin.check()).toBe(first)
  await first
  expect(can(state(), 'restore')).toBe(true)
  const logout = admin.logout()
  expect(state().phase).toBe('closing')
  expect(can(state(), 'edit')).toBe(false)
  await admin.logout()
  await admin.login(credentials)
  expect(admin.check()).toBe(logout)
  await logout
  expect(state()).toEqual({ phase: 'anonymous', reason: 'closed' })
  await admin.login(credentials)
  expect(state()).toEqual({ phase: 'anonymous', reason: 'rejected' })
  expect(posts().map(([, init]) => new Headers(init?.headers).get('X-CSRF-TOKEN')))
    .toEqual(['anon-token', 'signed-token', 'new-token'])
  expect(JSON.stringify(events)).not.toMatch(/synthetic-only|anon-token|signed-token|new-token/)
  for (const method of Object.values(storage)) expect(method).not.toHaveBeenCalled()
})

it('distingue solicitud inválida y CSRF, obtiene otro token y espera una nueva acción', async () => {
  await enter()
  respond(token(), error(400, 'invalid_request'), error(400, 'invalid_csrf'), token('new'))
  await admin.login(credentials)
  expect(state()).toEqual({ phase: 'anonymous', reason: 'invalid_request' })
  await admin.login(credentials)
  expect(state()).toEqual({ phase: 'anonymous', reason: 'invalid_csrf' })
  expect(posts()).toHaveLength(2)
  respond(session(), token())
  await admin.login(credentials)
  expect(new Headers(posts()[2][1]?.headers).get('X-CSRF-TOKEN')).toBe('new')
  expect(canPresent(state())).toBe(true)
})

it('respeta Retry-After aunque se suspenda y compruebe otra vez la sesión', async () => {
  await enter()
  respond(token(), error(429, 'rate_limited', { 'Retry-After': '3' }))
  await admin.login(credentials)
  expect(admin.retryAfter()).toBe(3)
  admin.suspend()
  await enter()
  await vi.advanceTimersByTimeAsync(2999)
  await admin.login(credentials)
  expect(posts()).toHaveLength(1)
  await vi.advanceTimersByTimeAsync(1)
  expect(posts()).toHaveLength(1)
  respond(token(), absent())
  await admin.login(credentials)
  expect(posts()).toHaveLength(2)
})

it('un cuerpo ilegible del 429 no permite eludir la espera indicada en la cabecera', async () => {
  await enter()
  respond(token(), new Response('{', {
    status: 429, headers: { 'Retry-After': '5', 'Content-Type': 'application/problem+json' },
  }))
  await admin.login(credentials)
  expect(state()).toEqual({ phase: 'unavailable', reason: 'invalid_response' })
  await enter()
  await admin.login(credentials)
  expect(admin.retryAfter()).toBe(5)
  expect(posts()).toHaveLength(1)
})

it('oculta permisos en incertidumbre y distingue permiso insuficiente de revocación observada', async () => {
  await enter(true)
  respond(error(403, 'forbidden'), unavailable(), session(['availability']), absent())
  await admin.check()
  expect(state()).toEqual({ phase: 'unavailable', reason: 'forbidden' })
  expect(can(state(), 'restore')).toBe(false)
  await admin.check()
  expect(state()).toEqual({ phase: 'unavailable', reason: 'authentication_unavailable' })
  await admin.check()
  expect(can(state(), 'availability')).toBe(true)
  expect(can(state(), 'edit')).toBe(false)
  await admin.check()
  expect(state()).toEqual({ phase: 'lost' })
  expect(posts()).toHaveLength(0)
})

it('un antiforgery tardío tras suspender no habilita un POST ni reemplaza el nuevo contexto', async () => {
  await enter()
  const finish = hold()
  const login = admin.login(credentials)
  await tick()
  const signal = send.mock.calls[1][1]?.signal
  admin.suspend()
  expect(signal?.aborted).toBe(true)
  respond(absent(), token('fresh'), absent())
  const resume = admin.check()
  finish(token('old'))
  await login
  await resume
  expect(posts()).toHaveLength(0)
  await admin.login(credentials)
  expect(new Headers(posts()[0][1]?.headers).get('X-CSRF-TOKEN')).toBe('fresh')
})

it('espera el POST anterior antes de consultar cookies al volver y descarta la identidad tardía', async () => {
  observe()
  await enter()
  respond(token())
  const finish = hold()
  void admin.login(credentials)
  await tick()
  expect(posts()).toHaveLength(1)
  admin.suspend()
  respond(session(['availability'], 'two'))
  const resume = admin.check()
  await admin.login(credentials)
  await tick()
  expect(send).toHaveBeenCalledTimes(3)
  finish(session())
  await resume
  expect(events.filter(canPresent).map(s => s.session.userId)).toEqual(['two'])
  expect(posts()).toHaveLength(1)
})

it('el cierre invalida una comprobación pendiente y ninguna lectura anterior vuelve a abrir el panel', async () => {
  await enter(true)
  observe()
  const finish = hold()
  void admin.check()
  await tick()
  respond(token(), closed(), token())
  const logout = admin.logout()
  expect(state().phase).toBe('closing')
  expect(send.mock.calls[1][1]?.signal?.aborted).toBe(true)
  finish(session(['edit'], 'old'))
  await logout
  expect(state()).toEqual({ phase: 'anonymous', reason: 'closed' })
  expect(events.some(canPresent)).toBe(false)
  expect(posts()).toHaveLength(1)
})

it('reconcilia login perdido o inválido únicamente por consulta y sin reenviar credenciales', async () => {
  await enter()
  respond(token())
  send.mockRejectedValueOnce(new TypeError('offline'))
  await admin.login(credentials)
  expect(state()).toEqual({ phase: 'unavailable', reason: 'transport' })
  await admin.login(credentials)
  expect(posts()).toHaveLength(1)
  respond(absent(), token(), Response.json({ userId: 'partial' }), session())
  await admin.check()
  expect(state().phase).toBe('anonymous')
  await admin.login(credentials)
  expect(state()).toEqual({ phase: 'unavailable', reason: 'invalid_response' })
  await admin.check()
  expect(canPresent(state())).toBe(true)
  expect(posts()).toHaveLength(2)
})

it('reconciliar con 401 acredita ausencia, sin atribuirla al POST de cierre', async () => {
  await enter(true)
  respond(token(), unavailable(), absent())
  await admin.logout()
  expect(state().phase).toBe('logoutUncertain')
  await admin.check()
  expect(state()).toEqual({ phase: 'anonymous', reason: 'absent' })
  expect(posts()).toHaveLength(1)
})

it('conserva intención de cierre tras 503, transporte, contrato inválido y sesión aún vigente', async () => {
  await enter(true)
  observe()
  respond(token(), error(400, 'invalid_csrf'), unavailable())
  send.mockRejectedValueOnce(new TypeError('offline'))
  respond(Response.json({}), session(), session(), token('replacement'), closed(), token())
  await admin.logout()
  for (const reason of ['invalid_csrf', 'authentication_unavailable', 'transport', 'invalid_response']) {
    expect(state()).toEqual({ phase: 'logoutUncertain', reason })
    await admin.logout()
    await admin.login(credentials)
    expect(posts()).toHaveLength(1)
    await admin.check()
  }
  expect(state().phase).toBe('retryLogout')
  admin.suspend()
  await admin.check()
  expect(state().phase).toBe('retryLogout')
  expect(posts()).toHaveLength(1)
  await admin.logout()
  expect(new Headers(posts()[1][1]?.headers).get('X-CSRF-TOKEN')).toBe('replacement')
  expect(state()).toEqual({ phase: 'anonymous', reason: 'closed' })
  expect(events.some(canPresent)).toBe(false)
})

it('mantiene la intención al desmontar durante logout y espera su final antes de reconciliar', async () => {
  await enter(true)
  const unsubscribe = observe()
  respond(token())
  const finish = hold()
  void admin.logout()
  await tick()
  unsubscribe()
  respond(session())
  const resume = admin.check()
  await tick()
  expect(send).toHaveBeenCalledTimes(3)
  finish(unavailable())
  await resume
  expect(state().phase).toBe('retryLogout')
  expect(posts()).toHaveLength(1)
})

it('un fallo al renovar el token anónimo no desmiente un 204 ya recibido', async () => {
  await enter(true)
  respond(token(), closed(), unavailable())
  await admin.logout()
  expect(state()).toEqual({ phase: 'unavailable', reason: 'authentication_unavailable', logoutConfirmed: true })
  expect(canPresent(state())).toBe(false)
})
