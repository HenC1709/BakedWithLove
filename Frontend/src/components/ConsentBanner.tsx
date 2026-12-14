import { optionalServices } from '../data/optional-services'
import type { Choice } from '../services/useConsent'
import type { ConsentDecision } from '../services/consent'
import '../styles/consent.css'

/** Se puede recorrer la web sin responder. Solo Aceptar inicia los servicios indicados. */
export function ConsentBanner({ decision, decide }: {
  decision: ConsentDecision
  decide: (choice: Choice) => void
}) {
  return (
    <aside className="consent" aria-labelledby="consent-title" tabIndex={-1}>
      <div>
        <h2 id="consent-title">Cookies y servicios opcionales</h2>
        <p>Puedes usar la web sin aceptarlos y cambiar tu decisión en el pie de página.</p>
        {decision !== 'pending' && <p>Servicios {decision === 'accepted' ? 'activos' : 'desactivados'}.</p>}
        <ul>
          {optionalServices.map(service => (
            <li key={service.name}><strong>{service.name}</strong> · {service.purpose}</li>
          ))}
        </ul>
      </div>
      <div className="consent-actions">
        <button type="button" onClick={() => decide('rejected')}>
          {decision === 'accepted' ? 'Retirar permiso' : 'Rechazar'}
        </button>
        <button type="button" onClick={() => decide('accepted')}>Aceptar</button>
      </div>
    </aside>
  )
}
