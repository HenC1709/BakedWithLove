import { useEffect, useState } from 'react'
import { optionalServices } from '../data/optional-services'
import { activateOptionalServices, type ConsentDecision } from '../services/consent'
import '../styles/consent.css'

/** Se puede recorrer la web sin responder. Solo Aceptar inicia los servicios indicados. */
export function ConsentBanner() {
  const [decision, setDecision] = useState<ConsentDecision>('pending')

  useEffect(() => activateOptionalServices(optionalServices, decision), [decision])

  if (!optionalServices.length || decision !== 'pending') return null

  function decide(choice: 'accepted' | 'rejected') {
    setDecision(choice)
    document.getElementById('inicio')?.focus({ preventScroll: true })
  }

  return (
    <aside className="consent" aria-labelledby="consent-title">
      <div>
        <h2 id="consent-title">Cookies y servicios opcionales</h2>
        <p>Puedes usar la web sin aceptarlos. Solo se activarán si eliges Aceptar.</p>
        <ul>
          {optionalServices.map(service => (
            <li key={service.name}><strong>{service.name}</strong> · {service.purpose}</li>
          ))}
        </ul>
      </div>
      <div className="consent-actions">
        <button type="button" onClick={() => decide('rejected')}>Rechazar</button>
        <button type="button" onClick={() => decide('accepted')}>Aceptar</button>
      </div>
    </aside>
  )
}
