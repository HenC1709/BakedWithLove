import { ProductPhoto } from './ProductPhoto'
import type { CardProduct } from '../../models/product'

const pesos = new Intl.NumberFormat('es-CO', { maximumFractionDigits: 0 })
const service = { morning: 'mañana', midday: 'mediodía', afternoon: 'tarde' }

/** Solo muestra información alimentaria facilitada por el establecimiento. */
export function ProductCard({ product }: { product: CardProduct }) {
  const { name, photo, availability, priceCop, description } = product

  return (
    <article className="product">
      <div className="product-photo">
        <ProductPhoto key={photo} src={photo} name={name} />
        {availability && (
          <strong className="stock">
            {availability === 'soldOut' ? 'Agotado' : 'Disponible'}
            {product.sample && ' · Muestra'}
          </strong>
        )}
      </div>
      <div className="product-info">
        <h4>{name}</h4>
        {priceCop !== undefined && (
          <strong className="price" aria-label={pesos.format(priceCop) + ' pesos colombianos'}>
            ${pesos.format(priceCop)}
          </strong>
        )}
      </div>
      {description && <p>{description}</p>}
      <details>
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
