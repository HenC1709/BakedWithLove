import type { PublicMenu } from '../../models/public-menu'
import type { TimeSlot } from '../../services/menu-schedule'
import { menuGroups } from '../../services/public-menu'
import { ProductCard } from './ProductCard'
import '../../styles/products.css'

export function MenuGroups({ menu, slot }: { menu: PublicMenu; slot: TimeSlot | null }) {
  const groups = menuGroups(menu, slot)
  if (!menu.products.length) return <p role="status">La carta aún no tiene productos.</p>
  if (!groups.length) return <p role="status">Aún no hay productos en esta franja. Consulta Toda la carta.</p>

  return (
    <div className="menu-groups" key={slot ?? 'all'}>
      {groups.map(({ id, name, products }) => (
        <section key={id} className="menu-group" aria-labelledby={id}>
          <header>
            <h3 id={id}>{name}</h3>
            <span>{products.length} {products.length === 1 ? 'producto' : 'productos'}</span>
          </header>
          <div className="product-grid">
            {products.map(product => <ProductCard key={product.id} product={product} />)}
          </div>
        </section>
      ))}
    </div>
  )
}
