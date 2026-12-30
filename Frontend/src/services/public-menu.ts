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

// El servidor emite UTC con hasta siete decimales. Date.parse pierde las fracciones inferiores a 1 ms.
function instant(utc: string) {
  return utc.slice(0, -1).replace('.', '').padEnd(26, '0')
}

function advances(current: PublicMenu, next: PublicMenu) {
  if (next.sequence !== current.sequence) return next.sequence > current.sequence
  return next.revisionId === current.revisionId && instant(next.asOf) > instant(current.asOf)
}

/** Cada efecto posee una sola lectura, inicial o al próximo cambio anunciado por el servidor. */
export function loadMenuAtChange(current: PublicMenu | undefined, accept: (menu: PublicMenu | 'error') => void) {
  const controller = new AbortController()
  const { signal } = controller

  async function load() {
    try {
      const next = await readPublicMenu(signal)
      if (!signal.aborted && (!current || advances(current, next))) accept(next)
    } catch {
      if (!signal.aborted) accept('error')
    }
  }

  let timer: ReturnType<typeof setTimeout> | undefined
  if (!current) void load()
  else {
    const delay = Date.parse(current.service.nextChangeAt) - Date.parse(current.asOf)
    if (delay > 0) timer = setTimeout(load, delay)
  }
  return () => {
    clearTimeout(timer)
    controller.abort()
  }
}
