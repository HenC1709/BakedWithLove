import type { Page } from '@playwright/test'
import type { MenuProduct, PublicMenu } from '../src/models/public-menu'
import { sharedProducts } from './shared-products'

const products = sharedProducts.map(({ id, name, slots }, index): MenuProduct => {
  const cake = id === 'cheesecake'
  const latte = id === 'latte'
  const uuid = 'aaaa0000-0000-0000-0000-' + String(index + 1).padStart(12, '0')
  const photo = uuid.replace('aaaa', 'bbbb')
  return {
    id: uuid, name, slots,
    category: index === 0 ? 'breakfast' : index < 5 ? 'morningDesserts' : 'drinks',
    availability: latte ? 'soldOut' : 'available',
    priceCop: cake ? 14500 : latte ? 7200 : 6000,
    description: cake ? 'Cheesecake artesanal acompañado de una reducción de frutos rojos.' : name,
    photo: cake || latte ? {
      id: photo, alt: 'Foto de ' + name,
      thumbnailUrl: `/api/photos/${photo}/thumbnail`, fullUrl: `/api/photos/${photo}/full`,
    } : null,
  }
})

export const morning: PublicMenu = {
  revisionId: '12000000-0000-0000-0000-000000000001', sequence: 9, asOf: '2026-12-15T16:29:55Z',
  service: {
    timeZone: 'America/Bogota', localDate: '2026-12-15', isOpen: true,
    activeSlot: 'morning', nextChangeAt: '2026-12-15T16:30:00Z',
    today: {
      isExceptional: false, opens: '08:00', closes: '19:00',
      middayStarts: '11:30', afternoonStarts: '15:00',
    },
    weeklyHours: [
      { weekday: 0, opens: '09:00', closes: '18:00' },
      { weekday: 1, opens: null, closes: null },
      { weekday: 2, opens: '08:00', closes: '19:00' },
      { weekday: 3, opens: '08:00', closes: '19:00' },
      { weekday: 4, opens: '08:00', closes: '19:00' },
      { weekday: 5, opens: '08:00', closes: '20:00' },
      { weekday: 6, opens: '08:00', closes: '20:00' },
    ],
  },
  categories: [
    { id: 'breakfast', name: 'Desayunos' },
    { id: 'morningDesserts', name: 'Postres matutinos' },
    { id: 'drinks', name: 'Bebidas' },
  ],
  products,
}

export const midday: PublicMenu = {
  ...morning, asOf: '2026-12-15T16:30:00Z',
  service: { ...morning.service, activeSlot: 'midday', nextChangeAt: '2026-12-15T20:00:00Z' },
}
export const closed: PublicMenu = {
  ...morning, asOf: '2026-12-16T00:00:00Z',
  service: { ...morning.service, isOpen: false, activeSlot: null, nextChangeAt: '2026-12-16T05:00:00Z' },
}

export const cakeUrl = '**' + products[1].photo!.thumbnailUrl
export const latteUrl = '**' + products[7].photo!.thumbnailUrl

export async function serveMenu(page: Page, first = midday, ...changes: PublicMenu[]) {
  let current = first
  await page.route('**/api/menu', route => {
    const json = current
    current = changes.shift() ?? current
    return route.fulfill({ json })
  })
  await page.route(cakeUrl, route => route.fulfill({ path: 'src/assets/cheesecake.webp' }))
  await page.route(latteUrl, route => route.fulfill({ path: 'src/assets/latte.webp' }))
}
