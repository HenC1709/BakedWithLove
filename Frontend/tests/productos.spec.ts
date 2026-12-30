import { cakeUrl, latteUrl, serveMenu } from './menu-api'
import { expect, test } from '@playwright/test'

test.beforeEach(async ({ page }) => serveMenu(page))

test('reserva la foto durante la carga y distingue ausencia y error', async ({ page }) => {
  let release!: () => void
  const pending = new Promise<void>(resolve => { release = resolve })
  await page.route(cakeUrl, async route => {
    await pending
    await route.fallback()
  })
  await page.route(latteUrl, route => route.abort())
  await page.goto('/#carta', { waitUntil: 'domcontentloaded' })
  await page.getByRole('radio', { name: 'Toda la carta' }).check()
  const cake = page.locator('.product').filter({ hasText: 'Cheesecake' })
  const photo = cake.locator('.product-photo')
  const skeleton = cake.locator('.photo-skeleton')
  await photo.scrollIntoViewIfNeeded()
  const before = await photo.boundingBox()
  try {
    await expect(skeleton).toBeVisible()
    await expect(skeleton).toHaveCSS('animation-name', 'loading-photo')
    await page.emulateMedia({ reducedMotion: 'reduce' })
    await expect(skeleton).toHaveCSS('animation-name', 'none')
    await expect(photo.locator('img')).toHaveCSS('transition-duration', '0s')
  } finally {
    release()
  }
  await expect(photo.locator('img')).toHaveCSS('opacity', '1')
  await expect(skeleton).toHaveCount(0)
  expect(await photo.boundingBox()).toEqual(before)
  expect(before!.width / before!.height).toBeCloseTo(4 / 3, 2)
  const missing = page.locator('.product').filter({ hasText: 'Brownie' })
  await expect(missing).toContainText('Fotografía pendiente')
  await expect(missing.locator('img, .photo-skeleton')).toHaveCount(0)
  const latte = page.locator('.product').filter({ hasText: 'Latte' })
  await latte.scrollIntoViewIfNeeded()
  await expect(latte).toContainText('No se pudo cargar la foto')
  await expect(latte).toContainText('Agotado')
  await expect(latte.locator('img, .photo-skeleton')).toHaveCount(0)
})

test('la ficha publicada distingue el precio, el detalle y las existencias', async ({ page }) => {
  await page.goto('/#carta')
  await page.getByRole('radio', { name: 'Toda la carta' }).check()
  const cake = page.getByRole('article').filter({ hasText: 'Cheesecake' })
  await expect(cake).toContainText('$14.500')
  await expect(cake).toContainText('reducción de frutos rojos')
  await expect(cake).toContainText('Disponible')
  const summary = cake.locator('summary')
  await summary.press('Enter')
  await expect(cake.getByText(/mañana · mediodía · tarde/)).toBeVisible()
  await expect(cake).not.toContainText(/Alérgenos|Ingredientes|vegetariana|vegana/)
  await summary.press('Space')
  await expect(cake.getByText(/mañana · mediodía · tarde/)).toBeHidden()

  for (const name of ['Mañana', 'Mediodía', 'Tarde']) {
    await page.getByRole('radio', { name }).check()
    const latte = page.getByRole('article').filter({ hasText: 'Latte' })
    await expect(latte).toContainText('Agotado')
    await expect(latte.locator('.price')).toContainText('$7.200')
  }
})
