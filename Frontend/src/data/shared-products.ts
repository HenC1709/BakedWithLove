import type { ProductSelection } from '../models/product'

const allDay = ['morning', 'midday', 'afternoon'] as const
const morningAndAfternoon = ['morning', 'afternoon'] as const

/** Los identificadores locales son provisionales hasta integrar el catálogo de la API. */
export const sharedProducts: readonly ProductSelection[] = [
  { id: 'croissant', name: 'Croissant de mantequilla', slots: morningAndAfternoon },
  { id: 'cheesecake', name: 'Cheesecake de frutos rojos', slots: allDay },
  { id: 'brownie', name: 'Brownie artesanal', slots: allDay },
  { id: 'tarta-zanahoria', name: 'Tarta de zanahoria', slots: morningAndAfternoon },
  { id: 'galletas-chocolate', name: 'Galletas de chocolate', slots: morningAndAfternoon },
  { id: 'espresso', name: 'Espresso', slots: allDay },
  { id: 'cappuccino', name: 'Cappuccino', slots: allDay },
  { id: 'latte', name: 'Latte', slots: allDay },
  { id: 'chocolate-caliente', name: 'Chocolate caliente', slots: morningAndAfternoon },
  { id: 'limonada', name: 'Limonada natural', slots: allDay },
  { id: 'te-frio', name: 'Té frío', slots: allDay },
  { id: 'agua', name: 'Agua mineral', slots: allDay },
  { id: 'frappe', name: 'Frappé de café', slots: ['midday', 'afternoon'] },
]
