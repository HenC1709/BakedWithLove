import type { Product } from './product'
import type { TimeSlot } from '../services/menu-schedule'

type Hours = {
  opens: string | null
  closes: string | null
}

type MenuService = {
  timeZone: 'America/Bogota'
  localDate: string
  isOpen: boolean
  activeSlot: TimeSlot | null
  nextChangeAt: string
  today: Hours & {
    isExceptional: boolean
    middayStarts: string | null
    afternoonStarts: string | null
  }
  weeklyHours: (Hours & { weekday: 0 | 1 | 2 | 3 | 4 | 5 | 6 })[]
}

export type MenuProduct = Omit<Product, 'publication' | 'photo'> & {
  photo: { id: string; alt: string; thumbnailUrl: string; fullUrl: string } | null
}

export type PublicMenu = {
  revisionId: string
  sequence: number
  asOf: string
  service: MenuService
  categories: { id: MenuProduct['category']; name: string }[]
  products: MenuProduct[]
}
