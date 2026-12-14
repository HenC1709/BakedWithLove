import { useEffect, useRef, useState } from 'react'
import type { GalleryPhoto } from '../../data/gallery'
import { Photo } from '../Photo'
import '../../styles/viewer.css'

type Props = {
  photos: GalleryPhoto[]
  initial: number
  onClose: () => void
}

/** El diálogo nativo mantiene el foco dentro y admite Escape. Solo se recorre el filtro actual. */
export function PhotoViewer({ photos, initial, onClose }: Props) {
  const dialog = useRef<HTMLDialogElement>(null)
  const [index, setIndex] = useState(initial)
  const [zoom, setZoom] = useState(false)
  const photo = photos[index]
  const multiple = photos.length > 1

  useEffect(() => {
    dialog.current?.showModal()
  }, [])

  function move(step: number) {
    setZoom(false)
    setIndex(current => (current + step + photos.length) % photos.length)
  }

  return (
    <dialog
      className="viewer" ref={dialog} aria-label="Fotografías de referencia"
      onClose={onClose}
      onKeyDown={event => {
        if (!multiple || !['ArrowLeft', 'ArrowRight'].includes(event.key)) return
        event.preventDefault()
        move(event.key === 'ArrowRight' ? 1 : -1)
      }}
    >
      <div className="viewer-bar">
        <span role="status">{index + 1} de {photos.length} · {photo.title ?? photo.category}</span>
        <button type="button" onClick={() => dialog.current?.close()}>Cerrar ×</button>
      </div>
      <div className="viewer-image" key={photo.src} tabIndex={zoom ? 0 : undefined} data-zoom={zoom}
        role="group" aria-label="Fotografía"
        onKeyDown={event => { if (zoom) event.stopPropagation() }}
      >
        <div className="photo-frame">
          <Photo src={photo.src} name={photo.alt} />
        </div>
      </div>
      {photo.description && <p>{photo.description}</p>}
      <div className="viewer-bar">
        {multiple && <button type="button" onClick={() => move(-1)}>← Anterior</button>}
        <button type="button" aria-pressed={zoom} aria-label="2× · Zoom doble" onClick={() => setZoom(!zoom)}>
          2×
        </button>
        {multiple && <button type="button" onClick={() => move(1)}>Siguiente →</button>}
      </div>
    </dialog>
  )
}
