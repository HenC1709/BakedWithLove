import type { TimeSlot } from '../../services/menu-schedule'

const labels = {
  morning: 'Mañana',
  midday: 'Mediodía',
  afternoon: 'Tarde',
}

const slots = [null, 'morning', 'midday', 'afternoon'] as const

type SelectorProps = {
  active: TimeSlot | null | undefined
  selected: TimeSlot | null
  onSelect: (slot: TimeSlot | null) => void
  automatic: boolean
  onReset: () => void
}

/** La marca de servicio sigue la API aunque el visitante esté consultando otra franja. */
export function TimeSlotSelector({ active, selected, onSelect, automatic, onReset }: SelectorProps) {
  return (
    <>
      <div className="service">
        <p role="status">
          {active === undefined ? 'No podemos confirmar si estamos abiertos.' : active
            ? <>Abierto · Servicio de <strong>{labels[active].toLowerCase()}</strong></>
            : 'Actualmente estamos cerrados. Puedes consultar nuestra carta y planificar tu próxima visita.'}
        </p>
        <label>
          <input
            type="checkbox"
            checked={automatic}
            onChange={event => event.target.checked ? onReset() : onSelect(selected)}
          />
          Seguir horario
        </label>
      </div>
      <fieldset className="slot-selector" aria-label="Filtrar carta por franja">
        {slots.map(slot => (
          <label key={slot ?? 'all'}>
            <input
              type="radio"
              name="menu-slot"
              value={slot ?? 'all'}
              checked={selected === slot}
              onChange={() => onSelect(slot)}
              onClick={() => { if (selected === slot) onSelect(slot) }}
            />
            <span>{slot ? labels[slot] : 'Toda la carta'}</span>
          </label>
        ))}
      </fieldset>
    </>
  )
}
