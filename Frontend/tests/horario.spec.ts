import { closed, midday, morning, serveMenu } from './menu-api'
import { expect, test } from '@playwright/test'

// El visitante puede estar en otro huso horario. El servicio sigue la hora de Bogotá.
test.use({ timezoneId: 'Asia/Tokyo' })

test('una franja vacía permite volver a las demás fichas', async ({ page }) => {
  await serveMenu(page, {
    ...midday, categories: [midday.categories[0]], products: [{ ...midday.products[0], slots: ['morning'] }],
  })
  await page.goto('/#carta')
  const menu = page.locator('#carta')
  await menu.getByRole('radio', { name: 'Tarde' }).check()
  await expect(menu.getByText('Aún no hay productos en esta franja.', { exact: false })).toBeVisible()
  await expect(menu.locator('.product')).toHaveCount(0)
  await menu.getByRole('radio', { name: 'Toda la carta' }).check()
  await expect(menu.locator('.product')).toHaveCount(1)
})

test('la franja cambia a mediodía sin reemplazar la selección manual', async ({ page }) => {
  await serveMenu(page, morning, midday)
  await page.clock.install({ time: new Date('2026-12-15T16:28:00Z') })
  await page.clock.pauseAt(new Date('2026-12-15T16:29:55Z'))
  await page.goto('/#carta')

  const menu = page.locator('#carta')
  const status = menu.getByRole('status')
  const automatic = menu.getByRole('checkbox', { name: 'Seguir horario' })
  const afternoon = menu.getByRole('radio', { name: 'Tarde' })
  await expect(menu.getByRole('radio', { name: 'Mañana' })).toBeChecked()
  await expect(status).toContainText('Servicio de mañana')
  await afternoon.check()
  await expect(automatic).not.toBeChecked()

  await page.clock.fastForward(5_000)
  await expect(status).toContainText('Servicio de mediodía')
  await expect(afternoon).toBeChecked()
  await expect(menu.locator('.product')).toHaveCount(13)
  await expect(menu.getByText('Agotado')).toBeVisible()

  await automatic.check()
  await expect(menu.getByRole('radio', { name: 'Mediodía' })).toBeChecked()
  await expect(menu.locator('.product')).toHaveCount(9)
  await expect(menu.getByText('Agotado')).toBeVisible()
})

test('el cierre del viernes respeta la elección y permite volver a la carta completa', async ({ page }) => {
  const friday = {
    ...closed.service, localDate: '2026-12-18', today: { ...closed.service.today, closes: '20:00' },
  }
  await serveMenu(page, {
    ...closed, asOf: '2026-12-19T00:59:55Z',
    service: { ...friday, isOpen: true, activeSlot: 'afternoon', nextChangeAt: '2026-12-19T01:00:00Z' },
  }, {
    ...closed, asOf: '2026-12-19T01:00:00Z', service: { ...friday, nextChangeAt: '2026-12-19T05:00:00Z' },
  })
  await page.clock.install({ time: new Date('2026-12-19T00:58:00Z') })
  await page.clock.pauseAt(new Date('2026-12-19T00:59:55Z'))
  await page.goto('/#carta')
  const menu = page.locator('#carta')
  const morning = menu.getByRole('radio', { name: 'Mañana' })
  await expect(menu.getByRole('radio', { name: 'Tarde' })).toBeChecked()
  await morning.check()
  await page.clock.fastForward(5_000)
  await expect(menu.getByRole('status')).toContainText('Actualmente estamos cerrados')
  await expect(morning).toBeChecked()
  await expect(menu.locator('.product')).toHaveCount(12)
  await menu.getByRole('checkbox', { name: 'Seguir horario' }).check()
  await expect(menu.getByRole('radio', { name: 'Toda la carta' })).toBeChecked()
  await expect(menu.locator('.product')).toHaveCount(13)
})

test('una respuesta nueva conserva Toda la carta manual y el orden de la API', async ({ page }) => {
  const [first, second] = morning.products
  const products = [
    { ...second, name: 'Producto Z', priceCop: 8300, photo: null },
    { ...first, name: 'Producto A', category: second.category },
  ]
  const categories = [morning.categories[1]]
  await serveMenu(page, { ...morning, products, categories }, {
    ...midday, categories, sequence: morning.sequence + 1,
    products: [{ ...products[0], availability: 'soldOut' }, products[1]],
  })
  await page.clock.install()
  await page.goto('/#carta')
  const menu = page.locator('#carta')
  const all = menu.getByRole('radio', { name: 'Toda la carta' })
  await menu.getByRole('radio', { name: 'Mañana' }).focus()
  await page.keyboard.press('ArrowLeft')
  await expect(all).toBeChecked()
  await expect(menu.locator('h3')).toHaveText(['Postres matutinos'])
  await expect(menu.locator('h4')).toHaveText(['Producto Z', 'Producto A'])
  await expect(menu.locator('.price').first()).toContainText('$8.300')
  await expect(menu.locator('.stock').first()).toHaveText('Disponible')
  await page.clock.fastForward(5000)
  await expect(menu.locator('.stock').first()).toHaveText('Agotado')
  await expect(all).toBeChecked()
  await expect(all).toBeFocused()
  await expect(menu.locator('.product')).toHaveCount(2)
})

test('carga, fallo y carta vacía tienen mensajes distintos y nunca muestran ejemplos', async ({ page }) => {
  let release!: () => void
  const held = new Promise<void>(resolve => { release = resolve })
  await page.route('**/api/menu', async route => {
    await held
    await route.fulfill({ status: 503, json: { status: 503, code: 'publication_unavailable' } })
  })
  const menu = page.locator('#carta')
  await page.goto('/#carta', { waitUntil: 'domcontentloaded' })
  try {
    await expect(menu.getByRole('status')).toHaveText('Cargando la carta…')
    await expect(menu.getByRole('article')).toHaveCount(0)
  } finally {
    release()
  }
  await expect(menu.getByRole('alert')).toHaveText('No pudimos cargar la carta.')
  await expect(menu.getByRole('status')).toHaveCount(0)
  await expect(menu.getByRole('article')).toHaveCount(0)
  await serveMenu(page, { ...midday, categories: [], products: [] })
  await page.reload()
  await expect(menu.getByText('La carta aún no tiene productos.')).toBeVisible()
  await expect(menu.getByRole('alert')).toHaveCount(0)
  await expect(menu.getByRole('article')).toHaveCount(0)
})
