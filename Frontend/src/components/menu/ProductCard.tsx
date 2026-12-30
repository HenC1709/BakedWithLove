import { Photo } from '../Photo'
import type { MenuProduct } from '../../models/public-menu'
import { menuCard } from '../../services/public-menu'

const pesos = new Intl.NumberFormat('es-CO', { maximumFractionDigits: 0 })
const service = { morning: 'mañana', midday: 'mediodía', afternoon: 'tarde' }

/** Solo muestra información alimentaria facilitada por el establecimiento. */
export function ProductCard({ product }: { product: MenuProduct }) {
  const { name, photo, availability, priceCop, description } = menuCard(product)

  return (
    <article className="product">
      <div className="product-photo photo-frame">
        <Photo key={photo} src={photo} name={product.photo?.alt ?? name}
          sizes="(min-width: 90rem) 387px, (min-width: 64rem) 28vw, (min-width: 38rem) 46vw, 100vw" />
        <strong className="stock">{availability === 'soldOut' ? 'Agotado' : 'Disponible'}</strong>
      </div>
      <div className="product-info">
        <h4>{name}</h4>
        <strong className="price">
          <span aria-hidden="true">${pesos.format(priceCop)}</span>
          <span className="sr-only">{pesos.format(priceCop)} pesos colombianos</span>
        </strong>
      </div>
      <p>{description}</p>
      <details id={`product-details-${product.id}`}>
        <summary>Información del producto</summary>
        <p>Franjas · {product.slots.map(slot => service[slot]).join(' · ')}</p>
        {product.allergens && <p><strong>Alérgenos</strong> · {product.allergens}</p>}
        {product.ingredients && <p>Ingredientes · {product.ingredients}</p>}
        {product.vegetarian && <p>Opción vegetariana</p>}
        {product.vegan && <p>Opción vegana</p>}
      </details>
    </article>
  )
}
