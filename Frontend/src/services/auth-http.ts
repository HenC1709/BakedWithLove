export type Credentials = { userName: string; password: string }
export type Permission = 'edit' | 'publish' | 'availability'
export type Session = { readonly userId: string; readonly permissions: readonly Permission[] }

const problems = {
  invalid_request: 400, invalid_csrf: 400, unauthenticated: 401, forbidden: 403,
  rate_limited: 429, authentication_unavailable: 503,
} as const

export type Failure = {
  ok: false
  code: keyof typeof problems | 'transport' | 'invalid_response' | 'insecure'
  seconds?: number
}

type Result<T> = { ok: true; value: T } | Failure
type Endpoint = 'session' | 'antiforgery' | 'login' | 'logout'
const invalid: Failure = { ok: false, code: 'invalid_response' }

function record(data: unknown): data is Record<string, unknown> {
  return typeof data === 'object' && data !== null && !Array.isArray(data)
}

function permission(value: unknown): value is Permission {
  return value === 'edit' || value === 'publish' || value === 'availability'
}

function session(data: unknown): Session | undefined {
  if (!record(data) || typeof data.userId !== 'string' || !data.userId.trim()) return
  const permissions: unknown = data.permissions
  if (!Array.isArray(permissions) || !permissions.every(permission)
    || new Set(permissions).size !== permissions.length) return
  return { userId: data.userId, permissions: Object.freeze(permissions) }
}

function token(data: unknown) {
  if (record(data) && typeof data.requestToken === 'string' && /^[!-~]+$/.test(data.requestToken)) {
    return data.requestToken
  }
}

function retrySeconds(response: Response) {
  const raw = response.headers.get('Retry-After') ?? ''
  const seconds = Number(raw)
  if (/^[0-9]+$/.test(raw) && seconds >= 1 && Number.isSafeInteger(seconds * 1000)) return seconds
}

function problem(endpoint: Endpoint, response: Response, data: unknown, seconds?: number): Failure {
  if (!record(data) || data.status !== response.status || typeof data.title !== 'string'
    || !data.title.trim() || typeof data.code !== 'string' || !Object.hasOwn(problems, data.code)) return invalid
  const code = data.code as keyof typeof problems
  if (problems[code] !== response.status) return invalid
  if (code === 'invalid_csrf' && endpoint !== 'login' && endpoint !== 'logout') return invalid
  if (code === 'rate_limited' && !seconds) return invalid
  return { ok: false, code }
}

async function request<T>(endpoint: Endpoint, init: RequestInit,
  decode: (data: unknown) => T | undefined): Promise<Result<T>> {
  if (location.protocol !== 'https:') return { ok: false, code: 'insecure' }
  let seconds: number | undefined
  try {
    const response = await fetch('/api/auth/' + endpoint, {
      ...init, mode: 'same-origin', credentials: 'same-origin', redirect: 'error', cache: 'no-store',
    })
    if (endpoint === 'logout' && response.status === 204) {
      const value = decode(null)
      return value === undefined ? invalid : { ok: true, value }
    }
    if (endpoint === 'login' && response.status === 429) seconds = retrySeconds(response)
    const mime = response.headers.get('Content-Type')?.split(';')[0].trim().toLowerCase()
    if (mime !== 'application/json' && mime !== 'application/problem+json') return { ...invalid, seconds }
    const data: unknown = await response.json()
    if (!response.ok) return { ...problem(endpoint, response, data, seconds), seconds }
    if (endpoint === 'logout' || response.status !== 200 || mime !== 'application/json') return invalid
    const value = decode(data)
    return value === undefined ? invalid : { ok: true, value }
  } catch (error) {
    return { ok: false, code: error instanceof SyntaxError ? 'invalid_response' : 'transport', seconds }
  }
}

export const authHttp = {
  session: (signal: AbortSignal) => request('session', { signal }, session),
  antiforgery: (signal: AbortSignal) => request('antiforgery', { signal }, token),
  login: ({ userName, password }: Credentials, csrf: string) => request('login', {
    method: 'POST', body: JSON.stringify({ userName, password }),
    headers: { 'Content-Type': 'application/json', 'X-CSRF-TOKEN': csrf },
  }, session),
  logout: (csrf: string) => request('logout', {
    method: 'POST', headers: { 'X-CSRF-TOKEN': csrf },
  }, () => null),
}
