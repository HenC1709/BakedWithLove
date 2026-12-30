import { serveMenu } from './menu-api'
import { expect, test, type Page } from '@playwright/test'

test.beforeEach(async ({ page }) => serveMenu(page))

const demo = 'http://127.0.0.1:5186/'
const key = 'bakedwithlove.consent.v1'

/** Simula un servicio local sin añadir opciones de ensayo a la aplicación compilada. */
async function simulate(page: Page) {
  await page.route('**/src/data/optional-services.ts*', route => route.fulfill({
    contentType: 'application/javascript',
    body: `
      const state = document.documentElement.dataset
      state.starts = '0'
      state.active = 'no'
      export const optionalServices = [{
        name: 'Servicio de prueba',
        purpose: 'Comprobar preferencias sin recopilar datos.',
        start() {
          state.starts = String(Number(state.starts) + 1)
          state.active = 'yes'
          const probe = event => event.detail.push(fetch('/ensayo-local'))
          window.addEventListener('probe', probe)
          return () => {
            window.removeEventListener('probe', probe)
            state.active = 'no'
          }
        }
      }]
    `,
  }))
  await page.goto(demo)
  await expect(page.locator('.consent')).toBeVisible()
  await expect(page.locator('html')).toHaveAttribute('data-starts', '0')
}

test('la compilación sin servicios omite el aviso, el almacenamiento y los terceros', async ({ page }) => {
  const external: string[] = []
  await page.route('**/*', route => {
    const url = new URL(route.request().url())
    if (url.origin === 'http://127.0.0.1:4173') return route.fallback()
    external.push(url.href)
    return route.abort()
  })
  await page.goto('/')
  await expect(page.locator('#pie')).toBeVisible()
  await expect(page.locator('.consent, #preferences')).toHaveCount(0)
  await page.locator('.expand-photo').first().click()
  await expect(page.locator('dialog img.loaded')).toBeVisible()
  expect(external).toEqual([])
  expect(await page.context().cookies()).toEqual([])
  expect(await page.evaluate(() => [localStorage.length, sessionStorage.length])).toEqual([0, 0])
})

test('rechazar persiste y se puede cambiar con teclado', async ({ page }) => {
  await simulate(page)
  await page.getByRole('button', { name: 'Rechazar' }).press('Enter')
  await expect(page.locator('#inicio')).toBeFocused()
  await page.reload()
  await expect(page.locator('#preferences')).toBeVisible()
  await expect(page.locator('.consent')).toHaveCount(0)
  await expect(page.locator('html')).toHaveAttribute('data-starts', '0')
  await page.locator('#preferences').press('Enter')
  await expect(page.locator('.consent')).toBeFocused()
  await page.getByRole('button', { name: 'Aceptar' }).press('Space')
  await expect(page.locator('html')).toHaveAttribute('data-active', 'yes')
  await expect(page.locator('#preferences')).toBeFocused()
})

test('aceptar persiste y retirar detiene el servicio incluso tras recargar', async ({ page }) => {
  await simulate(page)
  await page.getByRole('button', { name: 'Aceptar' }).click()
  await expect(page.locator('html')).toHaveAttribute('data-active', 'yes')
  await page.reload()
  await expect(page.locator('html')).toHaveAttribute('data-active', 'yes')
  await page.locator('#preferences').click()
  await page.getByRole('button', { name: 'Retirar permiso' }).click()
  await expect(page.locator('html')).toHaveAttribute('data-active', 'no')
  await page.reload()
  await expect(page.locator('#preferences')).toBeVisible()
  await expect(page.locator('html')).toHaveAttribute('data-starts', '0')
})

test('solo se permite la petición simulada entre aceptación y retirada', async ({ page }) => {
  let requests = 0
  await page.route('**/ensayo-local', route => {
    requests++
    return route.fulfill({ status: 204 })
  })
  async function probe(expected: number) {
    await page.evaluate(async () => {
      const pending: Promise<Response>[] = []
      window.dispatchEvent(new CustomEvent('probe', { detail: pending }))
      await Promise.all(pending)
    })
    expect(requests).toBe(expected)
  }
  await simulate(page)
  await probe(0)
  await page.getByRole('button', { name: 'Rechazar' }).click()
  await probe(0)
  await page.locator('#preferences').click()
  await page.getByRole('button', { name: 'Aceptar' }).click()
  await expect(page.locator('html')).toHaveAttribute('data-active', 'yes')
  await probe(1)
  await page.locator('#preferences').click()
  await page.getByRole('button', { name: 'Retirar permiso' }).click()
  await expect(page.locator('html')).toHaveAttribute('data-active', 'no')
  await probe(1)
})

test('sin almacenamiento la carta funciona y el permiso no se activa', async ({ page }) => {
  await page.addInitScript(() => Object.defineProperty(window, 'localStorage', {
    get() { throw new DOMException('Bloqueado', 'SecurityError') },
  }))
  await simulate(page)
  await page.getByRole('button', { name: 'Aceptar' }).click()
  await expect(page.getByRole('alert')).toBeVisible()
  await expect(page.locator('html')).toHaveAttribute('data-starts', '0')
  await page.getByRole('radio', { name: 'Toda la carta' }).check()
  await expect(page.locator('.product')).toHaveCount(13)
})

test('una decisión corrupta o para otra finalidad no autoriza el servicio', async ({ page }) => {
  await simulate(page)
  for (const value of ['{', JSON.stringify({ scope: 'otro', choice: 'accepted' })]) {
    await page.evaluate(([name, data]) => localStorage.setItem(name, data), [key, value])
    await page.reload()
    await expect(page.locator('.consent')).toBeVisible()
    await expect(page.locator('html')).toHaveAttribute('data-starts', '0')
  }
})
