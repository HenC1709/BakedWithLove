import { describe, expect, it } from 'vitest'
import { sharedProducts } from '../../src/data/shared-products'
import type { Product } from '../../src/models/product'
import { getPublishedProducts, productsForSlot } from '../../src/services/menu-products'

const sample: Product = {
  id: 'test', name: 'Prueba', priceCop: 1, description: 'Dato sintético',
  category: 'drinks', publication: 'published', availability: 'soldOut',
  slots: ['morning', 'midday', 'afternoon'],
}

describe('Carta pública', () => {
  it.each([null, 'morning', 'midday', 'afternoon'] as const)(
    'en %s conserva el agotado y excluye borradores y retirados', slot => {
      const products: Product[] = [
        { ...sample, id: 'borrador', publication: 'draft', availability: 'available' },
        sample,
        { ...sample, id: 'retirado', publication: 'retired' },
      ]
      const result = getPublishedProducts(products, slot)
      expect(result.map(product => product.id)).toEqual(['test'])
      expect(result[0].availability).toBe('soldOut')
    },
  )

  it('una ficha de varias franjas aparece una sola vez en la vista completa', () => {
    const all = productsForSlot(sharedProducts, null)
    expect(all).toHaveLength(13)
    expect(new Set(all.map(product => product.id)).size).toBe(13)
    expect(all.flatMap(product => product.slots)).toHaveLength(34)
    expect(productsForSlot(all, 'morning')).toHaveLength(12)
    expect(productsForSlot(all, 'midday')).toHaveLength(9)
    expect(productsForSlot(all, 'afternoon')).toHaveLength(13)
  })

  it('una franja sin coincidencias y una carta vacía devuelven listas vacías', () => {
    const morning: Product = { ...sample, slots: ['morning'], availability: 'available' }
    expect(getPublishedProducts([morning], 'afternoon')).toEqual([])
    expect(getPublishedProducts([], null)).toEqual([])
    expect(getPublishedProducts([morning], 'morning')).toEqual([morning])
  })
})
