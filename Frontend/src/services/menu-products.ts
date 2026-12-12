import type { Product, ProductSelection } from '../models/product'
import type { TimeSlot } from './menu-schedule'

/** Sin franja se consulta la carta completa, incluso fuera del horario de servicio. */
export function productsForSlot<T extends ProductSelection>(
  products: readonly T[],
  slot: TimeSlot | null,
): T[] {
  return products.filter(product => slot === null || product.slots.includes(slot))
}

/** Los agotados siguen publicados. Borradores y retirados quedan fuera de toda consulta pública. */
export function getPublishedProducts(products: readonly Product[], slot: TimeSlot | null) {
  return productsForSlot(products.filter(product => product.publication === 'published'), slot)
}
