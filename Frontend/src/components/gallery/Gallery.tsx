import { useState } from 'react'
import { categories, gallery, type GalleryPhoto } from '../../data/gallery'
import { Photo } from '../Photo'
import { PhotoViewer } from './PhotoViewer'
import '../../styles/gallery.css'

type Filter = 'Todas' | GalleryPhoto['category']
const filters: Filter[] = ['Todas', ...categories.filter(name => gallery.some(p => p.category === name))]
const ordered = [...gallery].sort((a, b) => Number(!!b.featured) - Number(!!a.featured))

/** Cada filtro conserva el orden editorial dentro de las fotos destacadas y las demás. */
export function Gallery() {
  const [filter, setFilter] = useState<Filter>('Todas')
  const [viewer, setViewer] = useState<{ index: number; trigger: HTMLButtonElement }>()
  const photos = ordered.filter(photo => filter === 'Todas' || photo.category === filter)

  return (
    <section id="galeria" className="gallery" tabIndex={-1} aria-labelledby="gallery-title">
      <header>
        <h2 id="gallery-title">Galería</h2>
        <p role="status">{photos.length === 1 ? '1 fotografía de referencia' : photos.length + ' fotografías de referencia'}</p>
      </header>
      {gallery.length > 0 && (
        <div className="gallery-filters" role="group" aria-label="Filtrar fotografías">
          {filters.map(name => (
            <button key={name} type="button" aria-pressed={filter === name} onClick={() => setFilter(name)}>
              {name}
            </button>
          ))}
        </div>
      )}
      {!photos.length && <p>Aún no hay fotografías publicadas.</p>}
      <div className="gallery-grid">
        {photos.map((photo, index) => (
          <figure key={photo.src}>
            <button
              className="photo-frame expand-photo" type="button" aria-haspopup="dialog"
              aria-label={`Ampliar foto de referencia. ${photo.title ?? photo.alt}`}
              onClick={event => setViewer({ index, trigger: event.currentTarget })}
            >
              <Photo src={photo.src} name={photo.alt}
                sizes="(min-width: 90rem) 590px, (min-width: 38rem) 46vw, 100vw" />
              <span aria-hidden="true">↗</span>
            </button>
            <figcaption>
              <strong>{photo.title ?? photo.category}</strong>
              {photo.featured && <span className="featured">Destacada</span>}
              {photo.description && <p>{photo.description}</p>}
            </figcaption>
          </figure>
        ))}
      </div>
      {viewer && (
        <PhotoViewer photos={photos} initial={viewer.index} onClose={() => {
          viewer.trigger.focus({ preventScroll: true })
          setViewer(undefined)
        }} />
      )}
    </section>
  )
}
