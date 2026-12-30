import type { CardProduct } from '../models/product'
import type { MenuProduct, PublicMenu } from '../models/public-menu'
import { productsForSlot } from './menu-products'
import { isPublicMenu } from './validate-public-menu'

export class MenuHttpError extends Error {
  constructor(readonly status: number) {
    super(`GET /api/menu: HTTP ${status}`)
  }
}

export class InvalidMenu extends TypeError {}

export async function readPublicMenu(signal?: AbortSignal): Promise<PublicMenu> {
  const response = await fetch('/api/menu', { signal, credentials: 'omit' })
  if (response.status !== 200) throw new MenuHttpError(response.status)

  const body: unknown = await response.json()
  if (!isPublicMenu(body)) throw new InvalidMenu('Respuesta incompatible con la carta pública')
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

// El servidor emite UTC con hasta siete decimales. Date.parse pierde las fracciones inferiores a 1 ms.
function instant(utc: string) {
  return utc.slice(0, -1).replace('.', '').padEnd(26, '0')
}

export function advances(current: PublicMenu, next: PublicMenu) {
  if (next.sequence !== current.sequence) return next.sequence > current.sequence
  return next.revisionId === current.revisionId && instant(next.asOf) > instant(current.asOf)
}
