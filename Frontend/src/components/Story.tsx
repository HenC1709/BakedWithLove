import { milestones, vision } from '../data/story'
import { Photo } from './Photo'
import '../styles/story.css'

/** La visión va fuera de la cronología para distinguir los planes de los hechos. */
export function Story() {
  return (
    <section id="historia" className="story" aria-labelledby="story-title" tabIndex={-1}>
      <header>
        <h2 id="story-title">Nuestra historia</h2>
        <div>
          <p>Somos Laura Mendoza y Daniel Martínez. Cuando empezamos, Laura probaba recetas
            y horneaba los postres. Daniel hacía las compras, llevaba las cuentas y atendía los pedidos.</p>
          <p>Seguimos trabajando juntos. Elegimos el nombre BakedWithLove por el tiempo y el cariño
            que dedicamos a cada receta. Queremos que tú también puedas tomarte tu tiempo en la mesa.</p>
        </div>
      </header>
      <ol aria-label="Trayectoria de BakedWithLove">
        {milestones.map(({ id, year, title, text, photo }) => (
          <li key={id}>
            <time dateTime={String(year)}>{year}</time>
            <div>
              <h3>{title}</h3>
              <p>{text}</p>
            </div>
            <div className="photo-frame">
              <Photo key={photo?.src} src={photo?.src} name={photo?.alt ?? title} />
            </div>
          </li>
        ))}
      </ol>
      <section className="vision" aria-labelledby="vision-title">
        <h3 id="vision-title">Visión <em>2030</em></h3>
        <p>{vision}</p>
      </section>
    </section>
  )
}
