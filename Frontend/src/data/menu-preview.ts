import cheesecake from '../assets/cheesecake.webp'
import latte from '../assets/latte.webp'
import type { CardProduct } from '../models/product'
import { sharedProducts } from './shared-products'

/** El ejemplo de Daniel y las existencias simuladas solo se usan en la maqueta. */
const samples: Partial<Record<string, Partial<Omit<CardProduct, 'id' | 'name' | 'slots'>>>> = {
  cheesecake: {
    photo: cheesecake,
    priceCop: 14500,
    description: 'Cheesecake artesanal acompañado de una reducción de frutos rojos.',
    availability: 'available',
  },
  latte: { availability: 'soldOut', photo: latte },
}

export const menuPreview: CardProduct[] = sharedProducts.map(product => {
  const sample = samples[product.id]
  return sample ? { ...product, ...sample, sample: true } : product
})
