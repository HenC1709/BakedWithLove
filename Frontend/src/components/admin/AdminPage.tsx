import { useEffect, useLayoutEffect, useRef, useSyncExternalStore } from 'react'
import { flushSync } from 'react-dom'
import { adminSession, can, canPresent, type SessionState } from '../../services/admin-session'
import { LoginForm } from './LoginForm'
import '../../styles/admin.css'

const permissions = [
  ['edit', 'Edición de la carta'],
  ['publish', 'Publicación'],
  ['availability', 'Gestión de disponibilidad'],
  ['restore', 'Restauración del historial'],
] as const

function useSession() {
  const state = useSyncExternalStore(adminSession.subscribe, adminSession.snapshot)
  useEffect(() => {
    // Retirar la identidad del DOM antes de que la página pueda quedar congelada.
    let suspended = false
    const hide = () => {
      suspended = true
      flushSync(() => adminSession.suspend())
    }
    const resume = () => {
      if (document.hidden) return
      suspended = false
      void adminSession.check()
    }
    const visibility = () => document.hidden ? hide() : resume()
    const show = (event: PageTransitionEvent) => {
      if (event.persisted && suspended) resume()
    }
    document.addEventListener('visibilitychange', visibility)
    window.addEventListener('pagehide', hide)
    window.addEventListener('pageshow', show)
    resume()
    return () => {
      document.removeEventListener('visibilitychange', visibility)
      window.removeEventListener('pagehide', hide)
      window.removeEventListener('pageshow', show)
    }
  }, [])
  return state
}

function sessionView(state: SessionState) {
  if (canPresent(state)) {
    const granted = permissions.filter(([key]) => can(state, key))
    return <>
      <h1 tabIndex={-1}>Sesión activa</h1>
      <p>Identificador de usuario<br /><strong>{state.session.userId}</strong></p>
      <h2>Permisos</h2>
      {granted.length
        ? <ul>{granted.map(([key, name]) => <li key={key}>{name}</li>)}</ul>
        : <p>Esta cuenta aún no tiene permisos asignados.</p>}
      <button type="button" onClick={adminSession.logout}>Cerrar sesión</button>
    </>
  }
  if (state.phase === 'anonymous' || state.phase === 'lost' || state.phase === 'authenticating') {
    return <LoginForm phase={state.phase} reason={state.phase === 'anonymous' ? state.reason : undefined} />
  }
  if (state.phase === 'retryLogout') {
    return <>
      <h1>La sesión sigue activa</h1>
      <p>El acceso permanece bloqueado. Vuelve a cerrar la sesión.</p>
      <button type="button" onClick={adminSession.logout}>Cerrar sesión</button>
    </>
  }
  if (state.phase === 'unavailable' || state.phase === 'logoutUncertain') {
    if (state.reason === 'insecure') return <>
      <h1>Conexión insegura</h1>
      <p role="alert">Abre la dirección de administración mediante HTTPS para iniciar sesión.</p>
    </>
    return <>
      <h1>{state.logoutConfirmed ? 'Sesión cerrada' : state.phase === 'logoutUncertain'
        ? 'Cierre sin confirmar' : 'Acceso en pausa'}</h1>
      <p role="alert">{state.reason === 'forbidden' ? 'No tienes permiso para esta acción.'
        : state.reason === 'invalid_csrf' ? 'La comprobación de seguridad falló. Comprueba tu sesión.'
        : 'No pudimos comprobar la sesión. Vuelve a intentarlo.'}</p>
      <button type="button" onClick={adminSession.check}>Comprobar sesión</button>
    </>
  }
  return <p role="status">{state.phase === 'closing' ? 'Cerrando sesión…' : 'Comprobando sesión…'}</p>
}

export function AdminPage() {
  const state = useSession()
  const main = useRef<HTMLElement>(null)
  useLayoutEffect(() => {
    if (document.hidden || state.phase === 'authenticating') return
    const root = main.current
    const target = root?.querySelector<HTMLElement>('input:enabled, button:enabled')
    if (canPresent(state)) root?.querySelector('h1')?.focus()
    else target?.focus()
  }, [state])

  return (
    <div className="admin">
      <header>
        <a className="brand" href="/">BakedWith<span>Love</span></a>
        <span>Administración</span>
      </header>
      <main ref={main}>{sessionView(state)}</main>
    </div>
  )
}
