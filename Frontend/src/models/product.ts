import type { TimeSlot } from '../services/menu-schedule'

export const productCategories = {
  breakfast: 'Desayunos',
  morningDesserts: 'Postres matutinos',
  lunch: 'Almuerzos gourmet',
  afternoonDesserts: 'Postres de tarde',
  drinks: 'Bebidas',
} as const

/** La selección preliminar solo incluye los datos confirmados por el restaurante. */
export type ProductSelection = Readonly<{
  id: string
  name: string
  slots: readonly [TimeSlot, ...TimeSlot[]]
}>

/** La disponibilidad pertenece a la ficha completa y se conserva al reasignar franjas. */
export type Product = ProductSelection & Readonly<{
  category: keyof typeof productCategories
  publication: 'draft' | 'published' | 'retired'
  availability: 'available' | 'soldOut'
  priceCop: number
  description: string
  photo?: string
  ingredients?: string
  allergens?: string
  vegetarian?: boolean
  vegan?: boolean
}>

/** La maqueta admite fichas incompletas sin convertirlas en productos publicados. */
export type CardProduct = ProductSelection & Partial<Omit<Product, 'publication' | 'category'>> & {
  sample?: boolean
}
