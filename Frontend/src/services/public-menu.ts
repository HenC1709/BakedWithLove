import type { CardProduct } from '../models/product'
import type { MenuProduct, PublicMenu } from '../models/public-menu'
import { productsForSlot } from './menu-products'
import { isPublicMenu } from './validate-public-menu'

export async function readPublicMenu(signal?: AbortSignal): Promise<PublicMenu> {
  const response = await fetch('/api/menu', { signal, credentials: 'omit' })
  if (response.status !== 200) throw new Error(`GET /api/menu: HTTP ${response.status}`)

  const body: unknown = await response.json()
  if (!isPublicMenu(body)) throw new TypeError('Respuesta incompatible con la carta pública')
  return body
}

export function menuGroups(menu: PublicMenu, slot = menu.service.activeSlot) {
  const products = productsForSlot(menu.products, slot)
  return menu.categories.map(category => ({
    ...category,
    products: products.filter(product => product.category === category.id),
  })).filter(group => group.products.length > 0)
}

export function menuCard({ photo, ...product }: MenuProduct): CardProduct {
  return photo ? { ...product, photo: photo.thumbnailUrl } : product
}
