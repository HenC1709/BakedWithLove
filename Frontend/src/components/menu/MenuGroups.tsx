import { sharedProducts } from '../../data/shared-products'
import { productCategories } from '../../models/product'
import { productsForSlot } from '../../services/menu-products'
import type { TimeSlot } from '../../services/menu-schedule'
import { ProductCard } from './ProductCard'
import '../../styles/products.css'

type Category = keyof typeof productCategories

/** Agrupación provisional de las 13 fichas hasta recibir las categorías individuales. */
function previewCategory(id: string, slot: TimeSlot | null): Category {
  if (id === 'croissant') return slot === 'afternoon' ? 'afternoonDesserts' : 'breakfast'
  if (id === 'tarta-zanahoria' || id === 'galletas-chocolate') {
    if (slot === 'morning') return 'breakfast'
    return slot === 'afternoon' ? 'afternoonDesserts' : 'morningDesserts'
  }
  if (id === 'cheesecake' || id === 'brownie') {
    return slot === 'morning' ? 'morningDesserts' : 'afternoonDesserts'
  }
  return 'drinks'
}

export function MenuGroups({ slot }: { slot: TimeSlot | null }) {
  const products = productsForSlot(sharedProducts, slot)
  const categories = Object.keys(productCategories) as Category[]

  if (!products.length) return <p role="status">Aún no hay productos en esta franja. Consulta Toda la carta.</p>

  return (
    <div className="menu-groups" key={slot ?? 'all'}>
      {categories.map(category => {
        const group = products.filter(product => previewCategory(product.id, slot) === category)
        const title = slot === 'midday' && category === 'afternoonDesserts'
          ? 'Postres'
          : productCategories[category]
        const pendingLunch = category === 'lunch' && (!slot || slot === 'midday')
        if (!group.length && !pendingLunch) return null

        return (
          <section key={category} className="menu-group" aria-labelledby={category}>
            <header>
              <h3 id={category}>{title}</h3>
              {group.length > 0 && <span>{group.length} {group.length === 1 ? 'producto' : 'productos'}</span>}
            </header>
            {group.length ? (
              <div className="product-grid">
                {group.map(product => <ProductCard key={product.id} product={product} />)}
              </div>
            ) : <p>Platos de almuerzo por confirmar.</p>}
          </section>
        )
      })}
    </div>
  )
}
