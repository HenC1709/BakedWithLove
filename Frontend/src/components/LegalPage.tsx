import type { legalDocuments } from '../data/legal'
import '../styles/legal.css'

/** Cada borrador tiene una URL compartible que funciona también al recargar. */
export function LegalPage({ document }: { document: typeof legalDocuments[number] }) {
  return (
    <main className="legal-page">
      <a className="brand" href="./#inicio">BakedWith<span>Love</span></a>
      <h1>{document.title}</h1>
      <p className="draft">
        <strong>Borrador pendiente de aprobación.</strong> Este texto requiere revisión profesional
        en Colombia antes de su publicación definitiva.
      </p>
      {document.sections.map(([title, text]) => (
        <section key={title}>
          <h2>{title}</h2>
          <p>{text}</p>
        </section>
      ))}
      <a className="menu-link" href="./#pie">Volver al pie de página</a>
    </main>
  )
}
