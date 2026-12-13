import { useState } from 'react'
import { thumbnails } from '../data/thumbnails'
import '../styles/photo.css'

type PhotoProps = {
  src?: string
  name: string
  sizes?: string
}

/** La URL como clave reinicia la carga al sustituir una foto. */
export function Photo({ src, name, sizes }: PhotoProps) {
  const [state, setState] = useState<'loading' | 'ready' | 'error'>('loading')

  if (!src || state === 'error') {
    return (
      <span className="photo-message">
        <svg aria-hidden="true" width="28" height="28" viewBox="0 0 24 24" fill="none"
          stroke="currentColor" strokeWidth="1.5" strokeLinejoin="round">
          <rect x="3" y="3" width="18" height="18" rx="3" />
          <circle cx="15.5" cy="8.5" r="2" />
          <path d="M3 16l5-5 10 10" />
        </svg>
        {src ? 'No se pudo cargar la foto' : 'Fotografía pendiente'}
      </span>
    )
  }

  const small = sizes && thumbnails.get(src)
  return (
    <>
      {state === 'loading' && <span className="photo-skeleton" aria-hidden="true" />}
      <img
        src={src} alt={name} width="1448" height="1086"
        srcSet={small ? `${small} 640w, ${src} 1448w` : undefined}
        sizes={sizes} loading={sizes ? 'lazy' : 'eager'} decoding="async"
        className={state === 'ready' ? 'loaded' : undefined}
        onLoad={() => setState('ready')}
        onError={() => setState('error')}
      />
    </>
  )
}
