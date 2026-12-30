import { useEffect, useRef, useState } from 'react'
import type { PublicMenu } from '../../models/public-menu'
import type { TimeSlot } from '../../services/menu-schedule'
import { loadMenuAtChange } from '../../services/public-menu'
import { MenuGroups } from './MenuGroups'
import { TimeSlotSelector } from './TimeSlotSelector'
import '../../styles/menu.css'

export function MenuSection() {
  const section = useRef<HTMLElement>(null)
  const [menu, setMenu] = useState<PublicMenu | 'error'>()
  // undefined sigue el servicio. null conserva la elección manual de toda la carta.
  const [manual, setManual] = useState<TimeSlot | null>()
  const active = menu && menu !== 'error' ? menu.service.activeSlot : null
  const selected = manual === undefined ? active : manual

  useEffect(() => {
    if (menu === 'error') return
    let mounted = true
    const stop = loadMenuAtChange(menu, async next => {
      // Al entrar por un ancla posterior, separar el ajuste tipográfico de la inserción de la carta.
      if (!menu && section.current && section.current.getBoundingClientRect().top < 0) {
        await document.fonts.ready
      }
      if (mounted) setMenu(next)
    })
    return () => {
      mounted = false
      stop()
    }
  }, [menu])

  return (
    <section ref={section} id="carta" className="menu" aria-labelledby="menu-title" aria-busy={!menu} tabIndex={-1}>
      <header className="menu-heading">
        <p>Nuestra carta</p>
        <h2 id="menu-title">Un sabor para cada momento.</h2>
        {!menu && <p role="status">Cargando la carta…</p>}
        {menu === 'error' && <p role="alert">No pudimos cargar la carta.</p>}
      </header>
      {menu && menu !== 'error' && (
        <>
          <TimeSlotSelector
            active={active}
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
