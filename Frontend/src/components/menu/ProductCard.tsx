import { useState } from 'react'
import type { Product, ProductSelection } from '../../models/product'

export type CardProduct = ProductSelection & {
  availability?: Product['availability']
  priceLabel?: string
  description?: string
  photo?: string
}

/** La caja 4:3 mantiene su tamaño durante la carga y si falla la foto. */
export function ProductCard({ product }: { product: CardProduct }) {
  const [loaded, setLoaded] = useState<string>()
  const [failed, setFailed] = useState<string>()
  const { name, photo, availability, priceLabel, description } = product

  return (
    <article className="product">
      <div className="product-photo">
        {photo && failed === photo ? <span>Foto no disponible</span> : (!photo || loaded !== photo) && (
          <svg aria-hidden="true" width="24" height="24" viewBox="0 0 24 24" fill="none"
            stroke="currentColor" strokeWidth="1.75" strokeLinejoin="round">
            <rect x="3" y="3" width="18" height="18" rx="3" />
            <circle cx="15.5" cy="8.5" r="2" />
            <path d="M3 16l5-5 10 10" />
          </svg>
        )}
        {photo && (
          <img
            src={photo} alt="" width="640" height="480" loading="lazy"
            className={loaded === photo ? 'loaded' : ''}
            onLoad={() => { setLoaded(photo); setFailed(undefined) }}
            onError={() => { setLoaded(undefined); setFailed(photo) }}
          />
        )}
        {availability === 'soldOut' && <strong className="sold-out">Agotado</strong>}
      </div>
      <div className="product-info">
        <h4>{name}</h4>
        {priceLabel && <strong className="price">{priceLabel}</strong>}
      </div>
      {description && <p>{description}</p>}
      {!priceLabel && <span className="price-placeholder" aria-hidden="true" />}
    </article>
  )
}
