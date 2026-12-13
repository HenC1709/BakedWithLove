import { useEffect, useState } from 'react'
import { getActiveSlot, watchActiveSlot, type TimeSlot } from '../../services/menu-schedule'
import { MenuGroups } from './MenuGroups'
import { TimeSlotSelector } from './TimeSlotSelector'
import '../../styles/menu.css'

/** undefined sigue el reloj. null conserva la elección manual de ver toda la carta. */
export function MenuSection() {
  const [active, setActive] = useState(() => getActiveSlot())
  const [manual, setManual] = useState<TimeSlot | null>()
  const selected = manual === undefined ? active : manual

  useEffect(() => watchActiveSlot(setActive), [])

  return (
    <section id="carta" className="menu" aria-labelledby="menu-title" tabIndex={-1}>
      <header className="menu-heading">
        <p>Nuestra carta</p>
        <h2 id="menu-title">Un sabor para cada momento.</h2>
        <p>Carta preliminar. Las fotos, los precios y la disponibilidad son de muestra.</p>
      </header>
      <TimeSlotSelector
        active={active}
        selected={selected}
        automatic={manual === undefined}
        onSelect={setManual}
        onReset={() => setManual(undefined)}
      />
      <MenuGroups slot={selected} />
    </section>
  )
}
