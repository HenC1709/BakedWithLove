import { closed, midday, morning, serveMenu } from './menu-api'
import { expect, test } from '@playwright/test'

/** Recorrido continuo de S6 con fechas de ensayo en Bogotá, sin cambiar el reloj del equipo. */
test('demo de BakedWithLove desde Inicio hasta los borradores legales', async ({ page }, info) => {
  const errors: string[] = []
  page.on('pageerror', error => errors.push(error.message))
  await page.route('**/*', route => {
    const url = new URL(route.request().url())
    if (url.origin === 'http://127.0.0.1:4173') return route.continue()
    errors.push(url.origin)
    return route.abort()
  })
  await serveMenu(page, morning, midday, {
    ...midday, asOf: '2026-12-15T20:00:00Z',
    service: { ...midday.service, activeSlot: 'afternoon', nextChangeAt: '2026-12-16T00:00:00Z' },
  }, closed)
  const capture = async (name: string) => {
    await page.evaluate(() => document.fonts.ready)
    await page.screenshot({ path: info.outputPath(name + '.png'), animations: 'disabled' })
  }
  const visit = async (id: string) => {
    await page.locator(`header nav a[href="#${id}"]`).click()
    await expect(page.locator('#' + id)).toBeInViewport()
  }

  await page.clock.install({ time: new Date('2026-12-15T16:28:00Z') })
  await page.clock.pauseAt(new Date('2026-12-15T16:29:55Z'))
  await page.goto('/')
  await expect(page.locator('#inicio')).toBeVisible()
  await expect(page.locator('.consent, #preferences')).toHaveCount(0)
  await capture('01-inicio')

  const menu = page.locator('#carta')
  await visit('carta')
  await expect(menu.getByRole('radio', { name: 'Mañana' })).toBeChecked()
  await menu.getByRole('radio', { name: 'Tarde' }).check()
  await page.clock.fastForward(5000)
  await expect(menu.getByRole('status')).toContainText('mediodía')
  await expect(menu.getByRole('radio', { name: 'Tarde' })).toBeChecked()
  await menu.getByRole('checkbox').check()
  await expect(menu.locator('.product')).toHaveCount(9)
  const cake = menu.getByRole('article').filter({ hasText: 'Cheesecake' })
  await expect(cake).toContainText('Disponible')
  await expect(menu.getByText('Agotado')).toBeVisible()
  await expect(menu.getByText('Fotografía pendiente').first()).toBeVisible()
  await cake.locator('summary').click()
  await expect(cake.locator('details p')).toBeVisible()
  await cake.evaluate(el => el.scrollIntoView({ block: 'center' }))
  await expect(cake.locator('img')).toHaveCSS('opacity', '1')
  await capture('02-producto')
  await page.clock.fastForward('03:30:00')
  await expect(menu.getByRole('radio', { name: 'Tarde' })).toBeChecked()
  await page.clock.fastForward('04:00:00')
  await expect(menu.getByRole('status')).toContainText('estamos cerrados')
  await expect(menu.getByRole('radio', { name: 'Toda la carta' })).toBeChecked()
  await expect(menu.locator('.product')).toHaveCount(13)
  await menu.evaluate(el => el.scrollIntoView())
  await capture('03-cierre')

  await visit('galeria')
  const gallery = page.locator('#galeria')
  await gallery.getByRole('button', { name: 'Bebidas' }).click()
  await gallery.locator('.expand-photo').click()
  const dialog = page.getByRole('dialog')
  await expect(dialog.locator('img')).toHaveCSS('opacity', '1')
  await capture('04-visor')
  await dialog.getByRole('button', { name: /Zoom doble/ }).click()
  await page.keyboard.press('Escape')
  await expect(gallery.locator('.expand-photo')).toBeFocused()
  await gallery.getByRole('button', { name: 'Todas' }).click()

  await visit('historia')
  await expect(page.locator('#historia time')).toHaveText(['2021', '2022', '2023', '2024', '2025', '2026'])
  await expect(page.locator('#historia .photo-message')).toHaveCount(6)
  await expect(page.locator('#vision-title')).toHaveText('Visión 2030')
  await capture('05-historia')
  await visit('contacto')
  await expect(page.locator('#contacto dd')).toHaveCount(7)
  await expect(page.locator('#contacto a, #contacto button')).toHaveCount(0)
  await capture('06-contacto')
  for (const slug of ['privacidad', 'cookies', 'terminos']) {
    await page.locator(`footer a[href="?documento=${slug}"]`).click()
    await expect(page.locator('.draft')).toContainText('pendiente de aprobación')
    await page.getByText('Volver al pie de página').click()
    await expect(page.locator('#pie')).toBeInViewport()
  }
  await page.getByText('Volver arriba').click()
  await expect(page.locator('#cabecera')).toBeFocused()
  expect(await page.context().cookies()).toEqual([])
  expect(errors).toEqual([])
})
