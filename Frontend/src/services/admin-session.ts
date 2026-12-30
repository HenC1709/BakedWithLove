import { authHttp, type Credentials, type Failure, type Permission, type Session } from './auth-http'

export type SessionState =
  | { phase: 'unchecked' | 'checking' | 'authenticating' | 'closing' | 'lost' }
  | { phase: 'anonymous'; reason?: 'closed' | 'absent' | 'rejected' | Failure['code'] }
  | { phase: 'authenticated'; session: Session }
  | { phase: 'unavailable' | 'logoutUncertain' | 'retryLogout'; reason?: Failure['code']; logoutConfirmed?: true }

export function canPresent(state: SessionState): state is Extract<SessionState, { phase: 'authenticated' }> {
  return state.phase === 'authenticated'
}

export function can(state: SessionState, action: Permission | 'restore') {
  if (!canPresent(state)) return false
  const permissions = state.session.permissions
  return action === 'restore' ? permissions.includes('edit') && permissions.includes('publish')
    : permissions.includes(action)
}

// Una sola instancia por documento. Desmontar la vista no libera un POST en curso.
function createSession() {
  let state: SessionState = { phase: 'unchecked' }
  const listeners = new Set<() => void>()
  let csrf: string | undefined
  let generation = 0
  let reading: AbortController | undefined
  let active: Promise<void> | undefined
  let closing = false
  let previouslyAuthenticated = false
  let retryAt = 0

  function publish(next: SessionState) {
    state = next
    for (const listener of listeners) listener()
  }

  function invalidate() {
    generation++
    csrf = undefined
    reading?.abort()
  }

  function suspend() {
    invalidate()
    publish({ phase: closing ? 'logoutUncertain' : 'unchecked' })
  }

  function unavailable(reason: Failure['code']) {
    csrf = undefined
    publish({ phase: closing ? 'logoutUncertain' : 'unavailable', reason })
  }

  function absent() {
    const lost = previouslyAuthenticated && !closing
    closing = previouslyAuthenticated = false
    csrf = undefined
    publish(lost ? { phase: 'lost' } : { phase: 'anonymous', reason: 'absent' })
  }

  // Las lecturas se pueden abortar. Las escrituras se dejan terminar antes de reconciliar cookies.
  function start(phase: 'checking' | 'authenticating' | 'closing', work: (id: number) => Promise<void>) {
    const id = generation
    const previous = active
    const task = Promise.resolve(previous).then(async () => {
      if (id === generation) await work(id)
    }).finally(() => {
      if (active === task) active = undefined
    })
    active = task
    publish({ phase })
    return task
  }

  async function refreshToken(id: number, logoutConfirmed = false) {
    csrf = undefined
    reading = new AbortController()
    const result = await authHttp.antiforgery(reading.signal)
    if (id !== generation) return false
    reading = undefined
    if (result.ok) csrf = result.value
    else if (logoutConfirmed) publish({ phase: 'unavailable', reason: result.code, logoutConfirmed: true })
    else if (result.code === 'unauthenticated') absent()
    else unavailable(result.code)
    return result.ok
  }

  function check() {
    if (['checking', 'authenticating', 'closing'].includes(state.phase)) return active
    invalidate()
    return start('checking', async id => {
      reading = new AbortController()
      const result = await authHttp.session(reading.signal)
      if (id !== generation) return
      reading = undefined
      if (!result.ok) {
        if (result.code === 'unauthenticated') absent()
        else unavailable(result.code)
        return
      }
      previouslyAuthenticated = true
      publish(closing ? { phase: 'retryLogout' } : { phase: 'authenticated', session: result.value })
    })
  }

  function retryAfter() {
    return Math.max(0, Math.ceil((retryAt - performance.now()) / 1000))
  }

  function login(credentials: Credentials) {
    if (closing || retryAfter() || (state.phase !== 'anonymous' && state.phase !== 'lost')) return
    return start('authenticating', async id => {
      if (!csrf && !await refreshToken(id)) return
      if (id !== generation || !csrf) return
      const result = await authHttp.login(credentials, csrf)
      // La cuota se aplica incluso si la vista se desmontó antes de recibir el rechazo.
      if (!result.ok && result.seconds) retryAt = performance.now() + result.seconds * 1000
      if (id !== generation) return
      if (result.ok) {
        previouslyAuthenticated = true
        if (await refreshToken(id) && id === generation) publish({ phase: 'authenticated', session: result.value })
        return
      }
      switch (result.code) {
        case 'invalid_csrf':
          if (!await refreshToken(id) || id !== generation) return
          break
        case 'unauthenticated':
          csrf = undefined
          publish({ phase: 'anonymous', reason: 'rejected' })
          return
        case 'invalid_request':
        case 'rate_limited':
          break
        default:
          unavailable(result.code)
          return
      }
      publish({ phase: 'anonymous', reason: result.code })
    })
  }

  function logout() {
    if (state.phase !== 'authenticated' && state.phase !== 'retryLogout'
      && !(state.phase === 'checking' && previouslyAuthenticated && !closing)) return
    if (state.phase === 'checking') invalidate()
    closing = true
    return start('closing', async id => {
      if (!csrf && !await refreshToken(id)) return
      if (id !== generation || !csrf) return
      const result = await authHttp.logout(csrf)
      if (id !== generation) return
      csrf = undefined
      if (!result.ok) {
        if (result.code === 'unauthenticated') absent()
        else unavailable(result.code)
        return
      }
      closing = previouslyAuthenticated = false
      if (await refreshToken(id, true) && id === generation) publish({ phase: 'anonymous', reason: 'closed' })
    })
  }

  function subscribe(listener: () => void) {
    listeners.add(listener)
    return () => {
      listeners.delete(listener)
      if (!listeners.size) suspend()
    }
  }

  return { subscribe, snapshot: () => state, check, suspend, login, logout, retryAfter }
}

export const adminSession = createSession()
