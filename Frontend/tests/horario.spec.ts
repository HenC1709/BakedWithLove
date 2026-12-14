import { expect, test } from '@playwright/test'

// El visitante puede estar en otro huso horario. El servicio sigue la hora de Bogotá.
test.use({ timezoneId: 'Asia/Tokyo' })

test('una franja vacía permite volver a las demás fichas', async ({ page }) => {
  await page.route('**/src/data/menu-preview.ts*', route => route.fulfill({
    contentType: 'application/javascript',
    body: "export const menuPreview = [{ id: 'test', name: 'Prueba', slots: ['morning'] }]",
  }))
  await page.goto('http://127.0.0.1:5186/#carta')
  const menu = page.locator('#carta')
  await menu.getByRole('radio', { name: 'Tarde' }).check()
  await expect(menu.getByText('Aún no hay productos en esta franja.', { exact: false })).toBeVisible()
  await expect(menu.locator('.product')).toHaveCount(0)
  await menu.getByRole('radio', { name: 'Toda la carta' }).check()
  await expect(menu.locator('.product')).toHaveCount(1)
})

test('la franja cambia a mediodía sin reemplazar la selección manual', async ({ page }) => {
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
  await expect(menu.getByText('Agotado · Muestra')).toBeVisible()

  await automatic.check()
  await expect(menu.getByRole('radio', { name: 'Mediodía' })).toBeChecked()
  await expect(menu.locator('.product')).toHaveCount(9)
  await expect(menu.getByText('Agotado · Muestra')).toBeVisible()
})

test('el cierre del viernes respeta la elección y permite volver a la carta completa', async ({ page }) => {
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
