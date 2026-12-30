import { serveMenu } from './menu-api'
import { expect, test } from '@playwright/test'

const documents = [
  ['privacidad', 'Política de Privacidad'],
  ['cookies', 'Política de Cookies'],
  ['terminos', 'Términos y Condiciones'],
]

test('los tres documentos se pueden abrir, recargar y abandonar con teclado', async ({ page }) => {
  await serveMenu(page)
  await page.goto('/')
  for (const [slug, title] of documents) {
    const link = page.getByRole('contentinfo').getByRole('link', { name: title })
    await link.press('Enter')
    await expect(page).toHaveURL('/?documento=' + slug)
    await page.reload()
    await expect(page).toHaveTitle(title + ' | BakedWithLove')
    await expect(page.getByRole('heading', { level: 1, name: title })).toBeVisible()
    await expect(page.getByText('Borrador pendiente de aprobación.')).toBeVisible()
    expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true)
    await page.getByRole('link', { name: 'Volver al pie de página' }).press('Enter')
    await expect(page.locator('#pie')).toBeFocused()
    await expect(page.locator('#pie')).toBeInViewport()
  }
})
