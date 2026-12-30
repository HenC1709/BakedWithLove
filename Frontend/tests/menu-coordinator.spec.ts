import { expect, test } from '@playwright/test'
import { midday, morning, serveMenu } from './menu-api'

test('StrictMode mantiene una consulta, vence el servicio y recupera la selección al volver', async ({ page }) => {
  await page.clock.install({ time: new Date('2026-12-15T16:28:00Z') })
  await page.clock.pauseAt(new Date('2026-12-15T16:29:55Z'))
  await serveMenu(page)
  let reads = 0
  let release!: () => void
  const held = new Promise<void>(resolve => { release = resolve })
  await page.route('**/api/menu', async route => {
    reads++
    if (reads === 1) return route.fulfill({ json: morning })
    if (reads === 2) return route.fulfill({ status: 503, json: { code: 'publication_unavailable' } })
    await held
    await route.fulfill({ json: midday })
  })
  const visibility = (hidden: boolean) => page.evaluate(value => {
    Object.defineProperty(document, 'hidden', { configurable: true, value })
    document.dispatchEvent(new Event('visibilitychange'))
  }, hidden)

  await page.goto('http://127.0.0.1:5186/#carta')
  const menu = page.locator('#carta')
  const afternoon = menu.getByRole('radio', { name: 'Tarde' })
  await expect(menu.getByRole('status')).toContainText('Servicio de mañana')
  await afternoon.check()
  expect(reads).toBe(1)
  const failed = page.waitForResponse(response => response.url().endsWith('/api/menu') && response.status() === 503)
  await page.clock.fastForward(5000)
  await failed
  await expect(menu.getByRole('status')).toHaveText('No podemos confirmar si estamos abiertos.')
  await expect(menu.getByRole('alert')).toContainText('Los precios y la disponibilidad')
  await expect(afternoon).toBeChecked()
  await expect(menu.locator('article')).toHaveCount(13)
  await visibility(true)
  await page.clock.fastForward(300_000)
  expect(reads).toBe(2)
  try {
    await visibility(false)
    await visibility(false)
    await expect(menu.locator('article')).toHaveCount(0)
    await expect(menu.getByRole('alert')).toContainText('La carta ya no está actualizada')
    await expect(menu.getByRole('button', { name: 'Consultando…' })).toBeDisabled()
    await expect.poll(() => reads).toBe(3)
  } finally {
    release()
  }
  await expect(menu.getByRole('status')).toContainText('Servicio de mediodía')
  await expect(menu.getByRole('alert')).toHaveCount(0)
  await expect(afternoon).toBeChecked()
  await expect(menu.locator('article')).toHaveCount(13)
  expect(reads).toBe(3)
})

test('el sondeo actualiza el precio sin perder foco, detalle ni posición de la tarjeta', async ({ page }) => {
  await page.clock.install({ time: new Date('2026-12-15T16:29:55Z') })
  await page.clock.pauseAt(new Date('2026-12-15T16:30:00Z'))
  const updated = midday.products.map((product, index) => index === 1
    ? { ...product, priceCop: 15500 } : product)
  await serveMenu(page, midday, {
    ...midday, products: updated, sequence: 10, revisionId: '12000000-0000-0000-0000-000000000002',
    asOf: '2026-12-15T16:31:00Z',
  })
  await page.goto('/#carta')
  const card = page.locator('#carta article').first()
  const summary = card.locator('summary')
  await expect(card.locator('.price')).toContainText('$14.500')
  await page.evaluate(() => document.fonts.ready)
  await summary.press('Enter')
  const before = await card.boundingBox()
  await page.clock.fastForward(59_999)
  await expect(card.locator('.price')).toContainText('$14.500')
  await page.clock.fastForward(1)
  await expect(card.locator('.price')).toContainText('$15.500')
  await expect(summary).toBeFocused()
  await expect(card.locator('details p')).toBeVisible()
  expect(await card.boundingBox()).toEqual(before)
})
