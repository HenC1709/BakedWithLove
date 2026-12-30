import { expect, test, type Page, type Route } from '@playwright/test'
import { installProbe, sessionMax } from './cls-observer'

const origin = 'https://admin.test'
const entry = origin + '/admin?documento=privacidad'
const identity = { userId: 'cuenta-sintética', permissions: ['availability'] }
const post = (page: Page) => page.getByRole('button', { name: 'Iniciar sesión' })
const user = (page: Page) => page.getByLabel('Usuario')
const password = (page: Page) => page.getByLabel('Contraseña')
const check = (page: Page) => page.getByRole('button', { name: 'Comprobar sesión' })
const logout = (page: Page) => page.getByRole('button', { name: 'Cerrar sesión' })
const privateId = (page: Page) => page.getByText(identity.userId, { exact: true })

function problem(route: Route, status: number, code: string, headers?: Record<string, string>) {
  return route.fulfill({ status, json: { status, code, title: 'Diagnóstico interno' }, headers })
}

function delayResponse() {
  let release!: () => void
  const pending = new Promise<void>(resolve => { release = resolve })
  return { pending, release }
}

// Se sirve el bundle local bajo un origen HTTPS simulado. Aquí no se evalúan cookies.
async function simulate(page: Page, handle: (route: Route, path: string) => Promise<void>) {
  const calls: string[] = []
  await page.route(origin + '/**', async route => {
    const { pathname } = new URL(route.request().url())
    if (pathname.startsWith('/api/auth/')) {
      const path = pathname.slice('/api/auth/'.length)
      calls.push(path)
      if (path === 'antiforgery') return route.fulfill({ json: { requestToken: 'synthetic-' + calls.length } })
      return handle(route, path)
    }
    if (pathname.startsWith('/api/')) return route.fulfill({ status: 503 })
    const response = await page.request.get(pathname)
    await route.fulfill({ response })
  })
  return calls
}

async function signIn(page: Page) {
  await user(page).fill('fixture')
  await password(page).fill('test-only')
  await password(page).press('Enter')
}

async function visibility(page: Page, hidden: boolean) {
  await page.evaluate(value => {
    Object.defineProperty(document, 'hidden', { configurable: true, value })
    document.dispatchEvent(new Event('visibilitychange'))
  }, hidden)
}

test('HTTP bloquea el formulario y las solicitudes privadas antes de evaluar el documento legal', async ({ page }) => {
  const requests: string[] = []
  page.on('request', r => requests.push(r.url()))
  await page.goto('/admin?documento=privacidad')
  await expect(page.getByRole('alert')).toContainText('HTTPS')
  await expect(page.locator('form, #carta')).toHaveCount(0)
  expect(requests.some(url => url.includes('/api/'))).toBe(false)
})

test('entrada y teclado, una sola escritura por intención y cierre confirmado', async ({ page }, info) => {
  await page.addInitScript({ content: installProbe })
  const initial = delayResponse()
  const login = delayResponse()
  const exit = delayResponse()
  const calls = await simulate(page, async (route, path) => {
    if (path === 'session') {
      await initial.pending
      return problem(route, 401, 'unauthenticated')
    }
    if (path === 'login') {
      await login.pending
      return route.fulfill({ json: { ...identity, permissions: ['edit', 'publish'] } })
    }
    await exit.pending
    return route.fulfill({ status: 204 })
  })
  await page.goto(entry)
  await expect(page.getByRole('status')).toHaveText('Comprobando sesión…')
  await expect(page.locator('form, #carta, li')).toHaveCount(0)
  initial.release()
  await expect(user(page)).toBeFocused()
  await expect(user(page)).toHaveAttribute('autocomplete', 'username')
  await expect(password(page)).toHaveAttribute('autocomplete', 'current-password')
  await expect(password(page)).toHaveAttribute('type', 'password')
  await page.evaluate(() => document.fonts.ready)
  const controls = await page.locator('a, input, button').evaluateAll(nodes =>
    nodes.map(node => node.getBoundingClientRect().height))
  expect(Math.min(...controls)).toBeGreaterThanOrEqual(44)
  await page.screenshot({ path: info.outputPath('login.png') })
  const report = await page.evaluate(() => window.clsProbe.finish())
  const cls = sessionMax(report.shifts)
  await info.attach('cls-admin', { body: JSON.stringify({ cls }), contentType: 'application/json' })
  expect(cls).toBeLessThanOrEqual(0.1)
  await user(page).fill('fixture')
  await page.keyboard.press('Tab')
  await expect(password(page)).toBeFocused()
  await password(page).fill('test-only')
  await page.keyboard.press('Tab')
  await expect(post(page)).toBeFocused()
  await page.keyboard.press('Enter')
  await page.keyboard.press('Enter')
  await expect(page.getByRole('button')).toBeDisabled()
  await expect(password(page)).toHaveValue('')
  login.release()
  await expect(page.getByRole('heading', { name: 'Sesión activa' })).toBeFocused()
  await expect(page.getByRole('listitem')).toHaveText(['Edición de la carta', 'Publicación', 'Restauración del historial'])
  await page.screenshot({ path: info.outputPath('active.png') })
  await page.keyboard.press('Tab')
  await expect(logout(page)).toBeFocused()
  await page.keyboard.press('Enter')
  await page.keyboard.press('Enter')
  await expect(privateId(page)).toHaveCount(0)
  await expect(page.getByRole('status')).toContainText('Cerrando')
  exit.release()
  await expect(user(page)).toBeFocused()
  await expect(page.getByRole('status')).toHaveText('Sesión cerrada.')
  expect(calls).toEqual(['session', 'antiforgery', 'login', 'antiforgery', 'logout', 'antiforgery'])
})

test('rechazo genérico, solicitudes inválidas, renovación CSRF y espera de la cuota', async ({ page }) => {
  await page.clock.install({ time: new Date('2026-12-15T16:29:55Z') })
  await page.clock.pauseAt(new Date('2026-12-15T16:30:00Z'))
  let attempts = 0
  const calls = await simulate(page, async (route, path) => {
    if (path === 'session') return problem(route, 401, 'unauthenticated')
    attempts++
    if (attempts === 1) return problem(route, 401, 'unauthenticated')
    if (attempts === 2) return problem(route, 400, 'invalid_request')
    if (attempts === 3) return problem(route, 400, 'invalid_csrf')
    if (attempts === 4) return problem(route, 429, 'rate_limited', { 'Retry-After': '3' })
    return route.fulfill({ json: { ...identity, permissions: [] } })
  })
  await page.goto(entry)
  for (const message of ['Revisa el usuario', 'Revisa los datos', 'seguridad', 'en 3 segundos']) {
    await signIn(page)
    await expect(page.getByRole('status')).toContainText(message)
    await expect(page.locator('body')).not.toContainText('Diagnóstico interno')
  }
  expect(calls.slice(-3)).toEqual(['login', 'antiforgery', 'login'])
  await page.clock.fastForward(2999)
  await expect(post(page)).toBeDisabled()
  await page.clock.fastForward(1)
  await expect(post(page)).toBeEnabled()
  expect(attempts).toBe(4)
  await signIn(page)
  await expect(page.getByText(/aún no tiene permisos/)).toBeVisible()
  await expect(page.getByRole('listitem')).toHaveCount(0)
})

test('login perdido, 403, 503 y respuesta inválida requieren comprobación sin cierre automático', async ({ page }, info) => {
  let reads = 0
  const calls = await simulate(page, async (route, path) => {
    if (path === 'login') return route.abort()
    reads++
    if (reads === 1) return problem(route, 401, 'unauthenticated')
    if (reads === 2) return problem(route, 403, 'forbidden')
    if (reads === 3) return problem(route, 503, 'authentication_unavailable')
    if (reads === 4) return route.fulfill({ json: { ...identity, permissions: ['unknown'] } })
    return route.fulfill({ json: identity })
  })
  await page.goto(entry)
  await signIn(page)
  await expect(check(page)).toBeFocused()
  await check(page).click()
  await expect(page.getByRole('alert')).toContainText('permiso')
  for (const n of [3, 4]) {
    await check(page).click()
    await expect.poll(() => reads).toBe(n)
    await expect(check(page)).toBeFocused()
    await expect(privateId(page)).toHaveCount(0)
    await expect(user(page)).toHaveCount(0)
  }
  await page.screenshot({ path: info.outputPath('uncertain.png') })
  await check(page).click()
  await expect(page.getByRole('listitem')).toHaveText(['Gestión de disponibilidad'])
  expect(calls.filter(c => c === 'login' || c === 'logout')).toEqual(['login'])
})

test('el cierre perdido mantiene el bloqueo ante 503 y 200 hasta otro intento explícito', async ({ page }) => {
  let reads = 0, writes = 0
  await simulate(page, async (route, path) => {
    if (path === 'logout') return ++writes === 1 ? route.abort() : route.fulfill({ status: 204 })
    if (++reads === 2) return problem(route, 503, 'authentication_unavailable')
    return route.fulfill({ json: identity })
  })
  await page.goto(entry)
  await logout(page).click()
  await expect(check(page)).toBeFocused()
  await expect(privateId(page)).toHaveCount(0)
  await check(page).click()
  await expect(check(page)).toBeFocused()
  await expect(privateId(page)).toHaveCount(0)
  await check(page).click()
  await expect(page.getByRole('heading')).toHaveText('La sesión sigue activa')
  await expect(privateId(page)).toHaveCount(0)
  await expect(page.getByRole('listitem')).toHaveCount(0)
  expect(writes).toBe(1)
  await logout(page).click()
  await expect(page.getByRole('status')).toHaveText('Sesión cerrada.')
  expect(writes).toBe(2)
})

test('401 tras cierre incierto presenta acceso sin atribuir éxito al POST', async ({ page }) => {
  let reads = 0
  await simulate(page, async (route, path) => {
    if (path === 'logout') return route.abort()
    return ++reads === 1 ? route.fulfill({ json: identity }) : problem(route, 401, 'unauthenticated')
  })
  await page.goto(entry)
  await logout(page).click()
  await check(page).click()
  await expect(user(page)).toBeFocused()
  await expect(page.getByRole('status')).toBeEmpty()
})

test('visibilidad e historial invalidan lecturas anteriores y ocultan una sesión revocada', async ({ page }) => {
  let reads = 0
  const slow = delayResponse()
  const restored = delayResponse()
  await simulate(page, async route => {
    const n = ++reads
    if (n === 2) await slow.pending
    if (n === 3) await restored.pending
    if (n >= 4) return problem(route, 401, 'unauthenticated')
    return route.fulfill({ json: n === 3 ? { ...identity, permissions: ['publish'] } : identity })
  })
  await page.goto(entry)
  await expect(privateId(page)).toBeVisible()
  await visibility(page, true)
  await expect(privateId(page)).toHaveCount(0)
  await visibility(page, false)
  await expect.poll(() => reads).toBe(2)
  await page.evaluate(() => {
    window.dispatchEvent(new PageTransitionEvent('pagehide', { persisted: true }))
    window.dispatchEvent(new PageTransitionEvent('pageshow', { persisted: true }))
    document.dispatchEvent(new Event('visibilitychange'))
  })
  slow.release()
  await expect.poll(() => reads).toBe(3)
  await expect(page.getByRole('listitem')).toHaveCount(0)
  restored.release()
  await expect(page.getByRole('listitem')).toHaveText(['Publicación'])
  await visibility(page, true)
  await visibility(page, false)
  await expect(user(page)).toBeFocused()
  await expect(page.getByRole('status')).toContainText('dejó de ser válida')
  await expect(privateId(page)).toHaveCount(0)
  expect(reads).toBe(4)
})
