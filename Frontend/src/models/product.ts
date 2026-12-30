import type { TimeSlot } from '../services/menu-schedule'

export const productCategories = {
  breakfast: 'Desayunos',
  morningDesserts: 'Postres matutinos',
  lunch: 'Almuerzos gourmet',
  afternoonDesserts: 'Postres de tarde',
  drinks: 'Bebidas',
} as const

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

export type CardProduct = Omit<Product, 'publication' | 'category'>
