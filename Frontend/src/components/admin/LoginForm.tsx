import { useEffect, useState, type FormEvent } from 'react'
import { adminSession, type SessionState } from '../../services/admin-session'

type LoginProps = {
  phase: 'anonymous' | 'lost' | 'authenticating'
  reason?: Extract<SessionState, { phase: 'anonymous' }>['reason']
}

function feedback({ phase, reason }: LoginProps) {
  if (phase === 'lost') return 'Tu sesión dejó de ser válida. Inicia sesión de nuevo.'
  switch (reason) {
    case 'rejected': return 'No pudimos iniciar sesión. Revisa el usuario y la contraseña.'
    case 'invalid_csrf': return 'La comprobación de seguridad falló. Vuelve a iniciar sesión.'
    case 'invalid_request': return 'Revisa los datos del formulario.'
  }
}

export function LoginForm(props: LoginProps) {
  const pending = props.phase === 'authenticating'
  const [wait, setWait] = useState(adminSession.retryAfter)
  useEffect(() => {
    const seconds = adminSession.retryAfter()
    if (!seconds) return
    setWait(seconds)
    const timer = setTimeout(() => setWait(0), seconds * 1000)
    return () => clearTimeout(timer)
  }, [props.phase])

  function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const form = event.currentTarget
    const user = form.elements.namedItem('userName') as HTMLInputElement
    const password = form.elements.namedItem('password') as HTMLInputElement
    void adminSession.login({ userName: user.value, password: password.value })
    password.value = ''
  }

  const error = feedback(props)
  return <>
    <h1>Iniciar sesión</h1>
    <form method="post" onSubmit={submit}>
      <label>Usuario
        <input name="userName" autoComplete="username" autoCapitalize="none" spellCheck={false}
          required readOnly={pending} />
      </label>
      <label>Contraseña
        <input name="password" type="password" autoComplete="current-password" required readOnly={pending} />
      </label>
      <button disabled={pending || wait > 0} type="submit">{pending ? 'Entrando…' : 'Iniciar sesión'}</button>
      <div role="status">
        {pending ? 'Comprobando los datos…' : wait ? `Vuelve a intentarlo en ${wait} ${wait === 1 ? 'segundo' : 'segundos'}.`
          : props.reason === 'closed' ? 'Sesión cerrada.' : error}
      </div>
    </form>
  </>
}
