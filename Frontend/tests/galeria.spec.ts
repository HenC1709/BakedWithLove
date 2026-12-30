import { serveMenu } from './menu-api'
import { expect, test } from '@playwright/test'

test.beforeEach(async ({ page }) => serveMenu(page))

test('las categorías disponibles filtran las fotos y Todas recupera el orden', async ({ page }) => {
  await page.goto('/#galeria')
  const gallery = page.locator('#galeria')
  const filters = gallery.getByRole('group', { name: 'Filtrar fotografías' })
  const figures = gallery.getByRole('figure')
  const cases = [
    ['Platos y postres', 'Cheesecake de frutos rojos'],
    ['Bebidas', 'Latte y croissant'],
    ['Instalaciones', 'El salón'],
    ['Procesos de preparación', 'Amasado a mano'],
  ]
  await expect(filters.getByRole('button')).toHaveText(['Todas', ...cases.map(([name]) => name)])
  await expect(figures.first()).toContainText('Destacada')
  const initial = await figures.allTextContents()
  for (const [name, title] of cases) {
    const button = filters.getByRole('button', { name })
    await button.click()
    await expect(button).toHaveAttribute('aria-pressed', 'true')
    await expect(filters.getByRole('button', { pressed: true })).toHaveCount(1)
    await expect(figures).toHaveCount(1)
    await expect(figures).toContainText(title)
    await expect(gallery.getByRole('status')).toContainText('1 fotografía')
  }
  await filters.getByRole('button', { name: 'Todas' }).press('Enter')
  await expect(figures).toHaveCount(4)
  expect(await figures.allTextContents()).toEqual(initial)
})

test('el visor recorre la selección, restablece el zoom y devuelve el foco', async ({ page }) => {
  await page.goto('/#galeria')
  const first = page.getByRole('button', { name: /Ampliar.*El salón/ })
  await first.press('Enter')
  const viewer = page.getByRole('dialog')
  const status = viewer.getByRole('status')
  await expect(viewer.getByRole('button', { name: /Cerrar/ })).toBeFocused()
  await expect(status).toContainText('1 de 4 · El salón')
  await page.keyboard.press('ArrowLeft')
  await expect(status).toContainText('4 de 4 · Latte')
  await page.keyboard.press('ArrowRight')
  const zoom = viewer.getByRole('button', { name: /Zoom doble/ })
  await zoom.press('Space')
  await expect(zoom).toHaveAttribute('aria-pressed', 'true')
  const image = viewer.getByRole('group', { name: 'Fotografía' })
  expect(await image.evaluate(el => el.scrollWidth / el.clientWidth)).toBeCloseTo(2, 1)
  await image.focus()
  await page.keyboard.press('ArrowRight')
  await expect.poll(() => image.evaluate(el => el.scrollLeft)).toBeGreaterThan(0)
  await expect(status).toContainText('1 de 4')
  await viewer.getByRole('button', { name: /Siguiente/ }).click()
  await expect(status).toContainText('2 de 4 · Cheesecake')
  await expect(zoom).toHaveAttribute('aria-pressed', 'false')
  await viewer.getByRole('button', { name: /Anterior/ }).click()
  await expect(status).toContainText('1 de 4')
  await page.keyboard.press('Escape')
  await expect(viewer).toHaveCount(0)
  await expect(first).toBeFocused()
})

test.describe('interacción táctil', () => {
  test.use({ hasTouch: true })

  test('el visor de una sola foto conserva el filtro al cerrar', async ({ page }) => {
    await page.goto('/#galeria')
    const drinks = page.getByRole('button', { name: 'Bebidas', exact: true })
    await drinks.tap()
    const trigger = page.getByRole('button', { name: /Ampliar.*Latte/ })
    await trigger.tap()
    const viewer = page.getByRole('dialog')
    await expect(viewer.getByRole('status')).toContainText('1 de 1')
    await expect(viewer.getByRole('button', { name: /Anterior|Siguiente/ })).toHaveCount(0)
    const zoom = viewer.getByRole('button', { name: /Zoom doble/ })
    await zoom.tap()
    await expect(zoom).toHaveAttribute('aria-pressed', 'true')
    await viewer.getByRole('button', { name: /Cerrar/ }).tap()
    await expect(trigger).toBeFocused()
    await expect(drinks).toHaveAttribute('aria-pressed', 'true')
  })
})

test('carga diferida, movimiento reducido y error conservan la caja de la foto', async ({ page }) => {
  let release!: () => void
  const held = new Promise<void>(resolve => { release = resolve })
  await page.route('**/*salon*.webp', async route => {
    await held
    await route.continue()
  })
  await page.route('**/*preparacion*.webp', route => route.abort())
  await page.emulateMedia({ reducedMotion: 'reduce' })
  await page.goto('/#galeria', { waitUntil: 'domcontentloaded' })
  const first = page.getByRole('button', { name: /Ampliar.*El salón/ })
  const size = () => first.evaluate(el => [el.clientWidth, el.clientHeight])
  const before = await size()
  try {
    await expect(first.locator('img')).toHaveAttribute('loading', 'lazy')
    await expect(first.locator('.photo-skeleton')).toHaveCSS('animation-name', 'none')
    await expect(first.locator('img')).toHaveCSS('transition-duration', '0s')
  } finally {
    release()
  }
  await expect(first.locator('img')).toHaveCSS('opacity', '1')
  expect(await size()).toEqual(before)
  const failed = page.getByRole('button', { name: /Ampliar.*Amasado/ })
  await failed.scrollIntoViewIfNeeded()
  await expect(failed).toContainText('No se pudo cargar la foto')
  await failed.click()
  await expect(page.getByRole('dialog')).toContainText('No se pudo cargar la foto')
  await page.keyboard.press('Escape')
  await expect(failed).toBeFocused()
})
