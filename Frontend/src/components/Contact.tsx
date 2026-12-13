import { weeklyHours } from '../data/business-hours'
import '../styles/contact.css'

const days = ['Domingo', 'Lunes', 'Martes', 'Miércoles', 'Jueves', 'Viernes', 'Sábado']
const pending = ['Teléfono', 'WhatsApp Business', 'Correo electrónico', 'Instagram', 'Facebook', 'Google Maps']

/** La semana empieza en lunes para la visita y en domingo en los datos compartidos. */
function WeeklyHours() {
  return (
    <div>
      <h3>Horario habitual</h3>
      <p>Hora de Colombia</p>
      <dl>
        {[1, 2, 3, 4, 5, 6, 0].map(day => {
          const hours = weeklyHours[day]
          return (
            <div key={day}>
              <dt>{days[day]}</dt>
              <dd>{hours ? `${hours.opens} – ${hours.closes}` : 'Cerrado'}</dd>
            </div>
          )
        })}
      </dl>
    </div>
  )
}

/** Los canales provisionales son texto hasta recibir los destinos oficiales. */
export function Contact() {
  return (
    <section id="contacto" className="contact" aria-labelledby="contact-title" tabIndex={-1}>
      <h2 id="contact-title">Contacto</h2>
      <div className="visit">
        <div>
          <h3>Ubicación provisional</h3>
          <p>Sector Caobos, San José de Cúcuta<br />Norte de Santander, Colombia</p>
          <p>Dirección exacta por confirmar.</p>
          <h3>Canales por confirmar</h3>
          <ul className="pending-channels">
            {pending.map(name => <li key={name}>{name}</li>)}
          </ul>
        </div>
        <WeeklyHours />
        <div>
          <h3>Antes de tu visita</h3>
          <ul className="facilities">
            <li>La entrada no tiene escalones. El baño no está completamente adaptado.</li>
            <li>Hay estacionamientos cercanos. El local no cuenta con estacionamiento propio.</li>
            <li>Puedes venir con tu mascota a la terraza exterior.</li>
            <li>Tenemos Wi-Fi para clientes.</li>
          </ul>
        </div>
      </div>
    </section>
  )
}
