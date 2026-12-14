import { legalDocuments } from '../data/legal'

/** Los enlaces legales se mantienen separados de los cinco destinos principales. */
export function SiteFooter({ onPreferences }: { onPreferences?: () => void }) {
  return (
    <footer className="site-footer" id="pie" tabIndex={-1}>
      <span>BakedWithLove</span>
      <nav aria-label="Documentos legales en borrador">
        {legalDocuments.map(({ slug, title }) => (
          <a key={slug} href={`?documento=${slug}`}>{title}</a>
        ))}
      </nav>
      {onPreferences && (
        <button type="button" id="preferences" onClick={() => {
          onPreferences()
          requestAnimationFrame(() => document.querySelector<HTMLElement>('.consent')?.focus())
        }}>Configurar cookies</button>
      )}
      <a href="#cabecera">Volver arriba</a>
    </footer>
  )
}
