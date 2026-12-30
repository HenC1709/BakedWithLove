import { serveMenu } from './menu-api'
import { expect, test } from '@playwright/test'

const links = [
  { name: 'Saltar al contenido', target: '#contenido' },
  { name: 'BakedWithLove, inicio', target: '#inicio' },
  { name: 'Nuestra carta', target: '#carta' },
  { name: 'Galería', target: '#galeria' },
  { name: 'Nuestra historia', target: '#historia' },
  { name: 'Contacto', target: '#contacto' },
  { name: 'Volver arriba', target: '#cabecera' },
]

test.beforeEach(async ({ page }) => {
  await serveMenu(page)
  await page.goto('/')
  await expect(page.locator('#carta .product').first()).toBeVisible()
  await expect(page.getByRole('heading', { level: 1 })).toHaveCount(1)
  await page.evaluate(() => document.fonts.ready)
})

test('la presentación cabe en el ancho disponible', async ({ page }) => {
  const overflow = await page.evaluate(() =>
    document.documentElement.scrollWidth - document.documentElement.clientWidth,
  )
  expect(overflow).toBeLessThanOrEqual(0)
  await expect(page.getByRole('main')).toBeVisible()
  await expect(page.getByRole('contentinfo')).toBeVisible()
})

test('con texto al 200 % se mantienen la página y el visor dentro del ancho', async ({ page }) => {
  await page.evaluate(() => { document.documentElement.style.fontSize = '200%' })
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true)
  await page.locator('.expand-photo').first().click()
  const dialog = page.getByRole('dialog')
  await expect(dialog).toBeVisible()
  expect(await dialog.evaluate(el => el.scrollWidth <= el.clientWidth)).toBe(true)
})

for (const [index, { name, target }] of links.entries()) {
  test(`Tab y Enter llevan de «${name}» a ${target}`, async ({ page }) => {
    if (target === '#cabecera') {
      await page.keyboard.press('Shift+Tab')
    } else {
      for (let step = 0; step <= index; step++) await page.keyboard.press('Tab')
    }

    const link = page.getByRole('link', { name, exact: true })
    await expect(link).toBeFocused()
    await expect(link).toBeInViewport()
    await expect(link).toHaveCSS('outline-style', 'solid')
    await page.keyboard.press('Enter')
    await expect(page.locator(target)).toBeFocused()
  })
}

test('la preferencia de movimiento reducido desactiva la entrada y las transiciones', async ({ page }) => {
  await page.emulateMedia({ reducedMotion: 'reduce' })
  await expect(page.locator('h1')).toHaveCSS('animation-name', 'none')
  for (const link of await page.getByRole('link').all()) {
    await expect(link).toHaveCSS('transition-duration', '0s')
  }
})

test('cada enlace apunta a un destino único y acepta clics', async ({ page }) => {
  for (const { name, target } of links) {
    const link = page.getByRole('link', { name, exact: true })
    await expect(link).toHaveAttribute('href', target)
    await expect(page.locator(target)).toHaveCount(1)
    if (target === '#contenido') await link.focus()
    await link.click()
    await expect(page).toHaveURL('/' + target)
  }
})
