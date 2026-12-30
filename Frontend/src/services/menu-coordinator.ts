import type { PublicMenu } from '../models/public-menu'
import { advances, InvalidMenu, MenuHttpError, readPublicMenu } from './public-menu'

const period = 60_000
const timeout = 15_000
const lifetime = 300_000

type Outcome = 'accepted' | 'discarded' | 'timeout' | 'transport' | 'invalid' | 'http'

export type MenuState = {
  lastAccepted?: PublicMenu
  acceptedAt?: number
  usable: boolean
  serviceKnown: boolean
  pending: boolean
  outcome?: Outcome
}

type Reading = { controller: AbortController; started: number }

export function watchPublicMenu(notify: (state: MenuState) => void) {
  let stopped = false
  let hidden = document.hidden
  let timer: ReturnType<typeof setTimeout> | undefined
  let current: Reading | undefined
  let lastAccepted: PublicMenu | undefined
  let acceptedAt: number | undefined
  let outcome: Outcome | undefined
  let periodicAt = Infinity
  let serviceUntil = -Infinity

  function cancel(reason: 'hidden' | 'unmounted' | 'timeout') {
    const reading = current
    current = undefined
    reading?.controller.abort(reason)
  }

  function publish(now: number) {
    clearTimeout(timer)
    const expires = acceptedAt === undefined ? -Infinity : acceptedAt + lifetime
    const usable = now < expires
    const serviceKnown = now < serviceUntil
    if (!serviceKnown) serviceUntil = -Infinity
    if (!hidden) {
      const next = Math.min(
        periodicAt,
        current ? current.started + timeout : Infinity,
        usable ? expires : Infinity,
        serviceKnown ? serviceUntil : Infinity,
      )
      timer = setTimeout(wake, Math.max(0, Math.ceil(next - performance.now())))
    }
    notify({ lastAccepted, acceptedAt, usable, serviceKnown, pending: !!current, outcome })
  }

  function failTimeout() {
    cancel('timeout')
    outcome = 'timeout'
  }

  async function read(reading: Reading) {
    let menu: PublicMenu | undefined
    let failure: Outcome = 'transport'
    try {
      menu = await readPublicMenu(reading.controller.signal)
    } catch (error) {
      if (error instanceof MenuHttpError) failure = 'http'
      else if (error instanceof SyntaxError || error instanceof InvalidMenu) failure = 'invalid'
    }

    // La petición puede terminar incluso después de abortar el transporte.
    if (current !== reading || stopped || hidden) return
    if (document.hidden) return visibilityChanged()
    const now = performance.now()
    if (now - reading.started >= timeout) {
      failTimeout()
    } else {
      current = undefined
      if (!menu) outcome = failure
      else if (lastAccepted && !advances(lastAccepted, menu)) outcome = 'discarded'
      else {
        lastAccepted = menu
        acceptedAt = now
        outcome = 'accepted'
        // Descontar la duración de la consulta sin comparar la hora civil del cliente con la del servidor.
        serviceUntil = reading.started + (Date.parse(menu.service.nextChangeAt) - Date.parse(menu.asOf))
      }
    }
    publish(now)
  }

  function wake(requested = false) {
    if (stopped || hidden) return
    if (document.hidden) return visibilityChanged()
    const now = performance.now()
    const change = now >= serviceUntil && serviceUntil !== -Infinity
    const due = now >= periodicAt || change || requested

    if (current && now - current.started >= timeout) failTimeout()
    if (!current && due) {
      // Cada lectura iniciada sustituye el próximo sondeo. No se encolan motivos.
      periodicAt = now + period
      current = { controller: new AbortController(), started: now }
      void read(current)
    }
    publish(now)
  }

  function visibilityChanged() {
    if (stopped || hidden === document.hidden) return
    hidden = document.hidden
    if (hidden) {
      cancel('hidden')
      publish(performance.now())
    } else {
      wake(true)
    }
  }

  document.addEventListener('visibilitychange', visibilityChanged)
  // StrictMode puede limpiar el efecto antes de la primera microtarea.
  void Promise.resolve().then(() => wake(true))

  return {
    retry: () => wake(true),
    stop() {
      stopped = true
      clearTimeout(timer)
      document.removeEventListener('visibilitychange', visibilityChanged)
      cancel('unmounted')
    },
  }
}
