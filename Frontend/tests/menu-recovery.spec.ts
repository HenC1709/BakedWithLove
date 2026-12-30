import { expect, test } from '@playwright/test'
import { closed, midday, serveMenu } from './menu-api'
import { installProbe, sessionMax } from './cls-observer'

test.beforeEach(async ({ page }) => {
  await page.clock.install({ time: new Date('2026-12-15T16:29:55Z') })
  await page.clock.pauseAt(new Date('2026-12-15T16:30:00Z'))
  await serveMenu(page)
})

test('el reintento por teclado bloquea duplicados y se recupera tras agotar el plazo', async ({ page }, info) => {
  let reads = 0
  let release!: () => void
  const held = new Promise<void>(resolve => { release = resolve })
  await page.route('**/api/menu', async route => {
    reads++
    if (reads === 1) return route.fulfill({ json: { error: 'detalle interno' } })
    if (reads === 2) await held
    await route.fulfill({ json: midday })
  })
  await page.goto('/#carta')
  const menu = page.locator('#carta')
  const retry = menu.getByRole('button')
  await expect(menu.getByRole('alert')).toHaveText('No pudimos cargar la carta.')
  await expect(menu).not.toContainText('detalle interno')
  await page.screenshot({ path: info.outputPath('fallo.png') })
  try {
    await retry.press('Enter')
    await expect(retry).toBeDisabled()
    await expect(retry).toHaveAccessibleName('Consultando…')
    await expect.poll(() => reads).toBe(2)
    await page.keyboard.press('Enter')
    await page.clock.fastForward(15_000)
    await expect(retry).toBeEnabled()
    await expect(retry).toBeFocused()
    await expect(menu.locator('article')).toHaveCount(0)
    expect(reads).toBe(2)
  } finally {
    release()
  }
  await retry.press('Enter')
  await expect(menu.getByRole('radio', { name: 'Mediodía' })).toBeFocused()
  await expect(menu.getByRole('alert')).toHaveCount(0)
  expect(reads).toBe(3)
  await page.route('**/api/menu', route => route.abort())
  await page.reload()
  await expect(menu.getByRole('alert')).toBeVisible()
  await expect(menu.locator('article')).toHaveCount(0)
})

test('un descarte mantiene la advertencia hasta confirmar el cierre con igual secuencia', async ({ page }, info) => {
  await page.addInitScript({ content: installProbe })
  let reads = 0
  await page.route('**/api/menu', route => {
    reads++
    if (reads === 2) return route.fulfill({ status: 503 })
    return route.fulfill({ json: reads === 4 ? closed : midday })
  })
  await page.goto('/#carta')
  const menu = page.locator('#carta')
  const card = menu.locator('article').first()
  const warning = menu.getByRole('alert')
  await expect(card).toBeVisible()
  await page.evaluate(() => document.fonts.ready)
  const before = await card.boundingBox()
  await page.clock.fastForward(60_000)
  await expect(warning).toHaveText('Los precios y la disponibilidad podrían estar desactualizados.')
  await expect(menu.getByRole('status')).toContainText('Abierto')
  expect(await card.boundingBox()).toEqual(before)
  await page.screenshot({ path: info.outputPath('aviso.png') })
  const report = await page.evaluate(() => window.clsProbe.finish())
  const cls = sessionMax(report.shifts)
  await info.attach('aviso', { body: JSON.stringify({ cls }), contentType: 'application/json' })
  expect(cls).toBeLessThanOrEqual(0.1)
  const afternoon = menu.getByRole('radio', { name: 'Tarde' })
  await afternoon.check()
  const summary = card.locator('summary')
  await summary.press('Enter')
  const discarded = page.waitForResponse('**/api/menu')
  await page.clock.fastForward(60_000)
  await discarded
  await expect(menu.getByRole('button', { name: 'Reintentar' })).toBeEnabled()
  await expect(warning).toBeVisible()
  await expect(summary).toBeFocused()
  await menu.getByRole('button').press('Enter')
  await expect(menu.getByRole('status')).toContainText('Actualmente estamos cerrados')
  await expect(warning).toHaveCount(0)
  await expect(afternoon).toBeChecked()
  await expect(afternoon).toBeFocused()
  await expect(card.locator('details p')).toBeVisible()
  expect(reads).toBe(4)
})

test('a los cinco minutos desaparecen las fichas aunque siga pendiente la consulta', async ({ page }, info) => {
  let reads = 0
  let release!: () => void
  const held = new Promise<void>(resolve => { release = resolve })
  await page.route('**/api/menu', async route => {
    reads++
    if (reads === 2) return route.abort()
    if (reads === 4) await held
    await route.fulfill({ json: reads === 5 ? closed : midday })
  })
  await page.goto('/#carta')
  const menu = page.locator('#carta')
  const all = menu.getByRole('radio', { name: 'Toda la carta' })
  await all.check()
  const retry = menu.getByRole('button')
  await page.clock.fastForward(60_000)
  await expect(retry).toBeEnabled()
  await retry.press('Enter')
  await expect.poll(() => reads).toBe(3)
  await expect(retry).toBeEnabled()
  await menu.locator('summary').first().press('Enter')
  try {
    await page.clock.fastForward(239_999)
    await expect(retry).toBeDisabled()
    await expect(menu.locator('details[open]')).toHaveCount(1)
    await page.clock.fastForward(1)
    await expect(menu.locator('article, fieldset, .price, .stock')).toHaveCount(0)
    await expect(menu.getByRole('alert')).toContainText('La carta ya no está actualizada')
    await expect(retry).toBeFocused()
    await expect(retry).toBeDisabled()
  } finally {
    release()
  }
  await expect(retry).toBeEnabled()
  await expect(menu.locator('article')).toHaveCount(0)
  await menu.evaluate(section => section.scrollIntoView())
  await page.screenshot({ path: info.outputPath('caducidad.png') })
  await retry.press('Enter')
  await expect(all).toBeChecked()
  await expect(all).toBeFocused()
  await expect(menu.locator('article')).toHaveCount(midday.products.length)
  await expect(menu.getByRole('alert')).toHaveCount(0)
})

test('la caducidad y la recuperación periódica respetan el límite CLS sin interacción', async ({ page }, info) => {
  await page.addInitScript({ content: installProbe })
  let reads = 0
  await page.route('**/api/menu', route => {
    reads++
    if (reads === 1) return route.fulfill({ json: midday })
    if (reads <= 6) return route.fulfill({ status: 503 })
    return route.fulfill({ json: { ...midday, asOf: '2026-12-15T16:36:00Z' } })
  })
  await page.goto('/#carta')
  const menu = page.locator('#carta')
  const card = menu.locator('article').first()
  await expect(card).toBeVisible()
  await page.evaluate(() => document.fonts.ready)
  for (let minute = 1; minute <= 5; minute++) {
    const response = page.waitForResponse('**/api/menu')
    await page.clock.fastForward(60_000)
    await response
    await expect(menu.getByRole('button', { name: 'Reintentar' })).toBeEnabled()
    await expect(menu.locator('article')).toHaveCount(minute === 5 ? 0 : 9)
  }
  await expect(menu.getByRole('alert')).toContainText('La carta ya no está actualizada')
  await page.screenshot({ path: info.outputPath('vencida.png') })
  await page.clock.fastForward(60_000)
  await expect(card).toBeVisible()
  await expect(menu.getByRole('checkbox')).toBeChecked()
  await expect(menu.getByRole('alert')).toHaveCount(0)
  await page.screenshot({ path: info.outputPath('recuperada.png') })
  const report = await page.evaluate(() => window.clsProbe.finish())
  const cls = sessionMax(report.shifts)
  await info.attach('ciclo', { body: JSON.stringify({ cls, shifts: report.shifts }), contentType: 'application/json' })
  expect(cls).toBeLessThanOrEqual(0.1)
})

test('el detalle sigue al producto entre categorías y devuelve el foco al filtro si se retira', async ({ page }) => {
  const cake = midday.products[1]
  const moved = {
    ...midday, sequence: 10, revisionId: '12000000-0000-0000-0000-000000000002',
    products: midday.products.map(p => p === cake ? { ...p, category: 'drinks' as const } : p),
  }
  await serveMenu(page, midday, moved, {
    ...moved, sequence: 11, revisionId: '12000000-0000-0000-0000-000000000003',
    products: midday.products.filter(p => p !== cake),
  })
  await page.goto('/#carta')
  const menu = page.locator('#carta')
  const card = menu.locator('article').filter({ hasText: cake.name })
  await card.locator('summary').press('Enter')
  await page.clock.fastForward(60_000)
  await expect(menu.locator('.menu-group').filter({ hasText: 'Bebidas' })).toContainText(cake.name)
  await expect(card.locator('details p')).toBeVisible()
  await expect(card.locator('summary')).toBeFocused()
  await page.clock.fastForward(60_000)
  await expect(card).toHaveCount(0)
  await expect(menu.getByRole('radio', { name: 'Mediodía' })).toBeFocused()
})
