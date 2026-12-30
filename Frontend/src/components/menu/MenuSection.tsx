import { useEffect, useRef, useState } from 'react'
import type { TimeSlot } from '../../services/menu-schedule'
import { watchPublicMenu, type MenuState } from '../../services/menu-coordinator'
import { MenuGroups } from './MenuGroups'
import { TimeSlotSelector } from './TimeSlotSelector'
import '../../styles/menu.css'

export function MenuSection() {
  const section = useRef<HTMLElement>(null)
  const [state, setState] = useState<MenuState>()
  const menu = state?.usable ? state.lastAccepted : undefined
  const failed = !menu && !!state?.outcome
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
      setState(next)
    })
    return () => {
      generation++
      coordinator.stop()
    }
  }, [])

  return (
    <section ref={section} id="carta" className="menu" aria-labelledby="menu-title" aria-busy={!menu && !failed} tabIndex={-1}>
      <header className="menu-heading">
        <p>Nuestra carta</p>
        <h2 id="menu-title">Un sabor para cada momento.</h2>
        {!menu && !failed && <p role="status">Cargando la carta…</p>}
        {failed && <p role="alert">No pudimos cargar la carta.</p>}
      </header>
      {menu && (
        <>
          <TimeSlotSelector
            active={state?.serviceKnown ? active : undefined}
            selected={selected}
            automatic={manual === undefined}
            onSelect={setManual}
            onReset={() => setManual(undefined)}
          />
          <MenuGroups menu={menu} slot={selected} />
        </>
      )}
    </section>
  )
}
