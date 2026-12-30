import { afterEach, beforeEach, expect, it, vi } from 'vitest'
import { authHttp } from '../../src/services/auth-http'

const signal = new AbortController().signal
const credentials = { userName: 'synthetic', password: 'test-only' }
const session = { userId: 'fixture', permissions: ['publish'] }
const send = vi.fn<typeof fetch>()

beforeEach(() => {
  send.mockReset()
  vi.stubGlobal('location', { protocol: 'https:' })
  vi.stubGlobal('fetch', send)
})
afterEach(() => { vi.unstubAllGlobals() })

it('bloquea las cuatro rutas antes de enviar datos por HTTP', async () => {
  vi.stubGlobal('location', { protocol: 'http:' })
  const results = await Promise.all([
    authHttp.session(signal), authHttp.antiforgery(signal),
    authHttp.login(credentials, 'token'), authHttp.logout('token'),
  ])
  expect(results.every(r => !r.ok && r.code === 'insecure')).toBe(true)
  expect(send).not.toHaveBeenCalled()
})

it('limita origen, caché, redirecciones, credenciales y cabeceras de las escrituras', async () => {
  send.mockResolvedValueOnce(Response.json({ requestToken: 'anonymous' }))
    .mockResolvedValueOnce(Response.json(session))
    .mockResolvedValueOnce(Response.json(session))
    .mockResolvedValueOnce(new Response(null, { status: 204 }))
  await authHttp.antiforgery(signal)
  const input = { ...credentials, extra: true }
  expect(await authHttp.login(input, 'anonymous')).toEqual({ ok: true, value: session })
  expect(await authHttp.session(signal)).toEqual({ ok: true, value: session })
  expect(await authHttp.logout('signed')).toEqual({ ok: true, value: null })
  expect(send.mock.calls.map(([url, init]) => [init?.method ?? 'GET', url])).toEqual([
    ['GET', '/api/auth/antiforgery'], ['POST', '/api/auth/login'],
    ['GET', '/api/auth/session'], ['POST', '/api/auth/logout'],
  ])
  for (const [, init] of send.mock.calls) {
    expect(init).toMatchObject({ credentials: 'same-origin', mode: 'same-origin', cache: 'no-store', redirect: 'error' })
  }
  expect(send.mock.calls.map(([, init]) => init?.body)).toEqual([undefined, JSON.stringify(credentials), undefined, undefined])
  expect(send.mock.calls.map(([, init]) => new Headers(init?.headers).get('X-CSRF-TOKEN')))
    .toEqual([null, 'anonymous', null, 'signed'])
})

it('rechaza identidades y capacidades inválidas y solo incorpora los campos públicos del DTO', async () => {
  for (const data of [null, {}, { ...session, userId: ' ' }, { ...session, permissions: 'edit' },
    { ...session, permissions: ['admin'] }, { ...session, permissions: ['edit', 'edit'] }]) {
    send.mockResolvedValueOnce(Response.json(data))
    expect(await authHttp.session(signal)).toEqual({ ok: false, code: 'invalid_response' })
  }
  send.mockResolvedValueOnce(Response.json({ ...session, extra: 'omit' }))
  expect(await authHttp.session(signal)).toEqual({ ok: true, value: session })
})

it('rechaza éxito con estado, cuerpo, tipo de contenido o token incorrectos', async () => {
  const invalid = { ok: false, code: 'invalid_response' }
  for (const response of [new Response(JSON.stringify(session)), Response.json(session, { status: 201 }),
    new Response('{', { headers: { 'Content-Type': 'application/json' } })]) {
    send.mockResolvedValueOnce(response)
    expect(await authHttp.session(signal)).toEqual(invalid)
  }
  send.mockResolvedValueOnce(Response.json({ requestToken: 'x\ny' }))
  expect(await authHttp.antiforgery(signal)).toEqual(invalid)
  send.mockResolvedValueOnce(Response.json({}))
  expect(await authHttp.logout('token')).toEqual(invalid)
})

it('exige ProblemDetails coherente y Retry-After entero positivo solo en login', async () => {
  const problem = { status: 429, code: 'rate_limited', title: 'Limited' }
  for (const raw of ['', '-1', '0', '1.5', 'tomorrow', '9007199254740992']) {
    send.mockResolvedValueOnce(Response.json(problem, { status: 429, headers: { 'Retry-After': raw } }))
    expect(await authHttp.login(credentials, 'token')).toEqual({ ok: false, code: 'invalid_response' })
  }
  for (const data of [problem, { ...problem, status: 401 }, { ...problem, code: 'unknown' },
    { status: 429, code: 'rate_limited' }]) {
    send.mockResolvedValueOnce(Response.json(data, { status: 429, headers: { 'Retry-After': '3' } }))
    expect(await authHttp.session(signal)).toEqual({ ok: false, code: 'invalid_response' })
  }
  send.mockResolvedValueOnce(Response.json({ status: 401, code: 'forbidden', title: 'Denied' }, { status: 401 }))
  expect(await authHttp.session(signal)).toEqual({ ok: false, code: 'invalid_response' })
})
