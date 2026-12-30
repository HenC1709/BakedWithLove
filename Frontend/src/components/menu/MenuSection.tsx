import { useEffect, useLayoutEffect, useRef, useState } from 'react'
import type { TimeSlot } from '../../services/menu-schedule'
import { watchPublicMenu, type MenuState } from '../../services/menu-coordinator'
import { MenuGroups } from './MenuGroups'
import { TimeSlotSelector } from './TimeSlotSelector'
import '../../styles/menu.css'

function noticeFor(state?: MenuState) {
  if (!state?.lastAccepted) return state?.outcome ? 'No pudimos cargar la carta.' : null
  if (!state.usable) return 'La carta ya no está actualizada. Vuelve a consultarla para ver los productos.'
  if (state.outcome !== 'accepted') return 'Los precios y la disponibilidad podrían estar desactualizados.'
  return null
}

export function MenuSection() {
  const section = useRef<HTMLElement>(null)
  const retry = useRef<() => void>(undefined)
  const focused = useRef<Element | null>(null)
  const expanded = useRef<string[]>([])
  const [state, setState] = useState<MenuState>()
  const menu = state?.usable ? state.lastAccepted : undefined
  const notice = noticeFor(state)
  const loading = !menu && !notice
  // undefined sigue el servicio. null conserva la elección manual de toda la carta.
  const [manual, setManual] = useState<TimeSlot | null>()
  const active = menu?.service.activeSlot ?? null
  const selected = manual === undefined ? active : manual

  useEffect(() => {
    let generation = 0
    let initial = true
    const coordinator = watchPublicMenu(async next => {
      const version = ++generation
      // Separar el primer render de la carta del ajuste tipográfico en anclas posteriores.
      if (initial && next.lastAccepted && section.current && section.current.getBoundingClientRect().top < 0) {
        await document.fonts.ready
      }
      if (version !== generation) return
      if (next.lastAccepted) initial = false
      const root = section.current
      focused.current = root?.contains(document.activeElement) ? document.activeElement : null
      expanded.current = root && next.usable
        ? Array.from(root.querySelectorAll('details[open]'), detail => detail.id) : []
      setState(next)
    })
    retry.current = coordinator.retry
    return () => {
      generation++
      retry.current = undefined
      coordinator.stop()
    }
  }, [])

  useLayoutEffect(() => {
    // Una ficha puede cambiar de grupo sin perder su identidad.
    for (const id of expanded.current) {
      const detail = document.getElementById(id)
      if (detail instanceof HTMLDetailsElement) detail.open = true
    }
    const previous = focused.current
    if (!previous || previous.isConnected || document.activeElement !== document.body) return
    const detail = previous.closest('details')
    const summary = detail && document.getElementById(detail.id)?.querySelector('summary')
    const fallback = section.current?.querySelector<HTMLElement>('.menu-retry, input[type="radio"]:checked')
    const destination = summary ?? fallback ?? section.current
    destination?.focus()
  }, [state])

  return (
    <section ref={section} id="carta" className="menu" aria-labelledby="menu-title" tabIndex={-1}>
      <header className="menu-heading">
        <p>Nuestra carta</p>
        <h2 id="menu-title">Un sabor para cada momento.</h2>
      </header>
      {menu && (
        <TimeSlotSelector
          active={state?.serviceKnown ? active : undefined}
          selected={selected}
          automatic={manual === undefined}
          onSelect={setManual}
          onReset={() => setManual(undefined)}
        />
      )}
      <div className="menu-feedback">
        {loading && <p role="status">Cargando la carta…</p>}
        {notice && (
          <>
            <p role="alert" id="menu-notice">{notice}</p>
            <button
              type="button" className="menu-retry" aria-describedby="menu-notice"
              aria-disabled={state?.pending}
              onClick={() => { if (!state?.pending) retry.current?.() }}
            >
              {state?.pending ? 'Consultando…' : 'Reintentar'}
            </button>
          </>
        )}
      </div>
      <div className="menu-results" aria-busy={state?.pending ?? true}>
        {menu && <MenuGroups menu={menu} slot={selected} />}
      </div>
    </section>
  )
}
