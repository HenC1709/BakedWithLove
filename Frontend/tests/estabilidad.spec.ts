import { serveMenu } from './menu-api'
import { expect, test } from '@playwright/test'
import { installProbe, sessionMax } from './cls-observer'

for (const section of ['carta', 'galeria']) {
  test(`CLS durante la carga de ${section} con imágenes retenidas`, async ({ page }, testInfo) => {
    await serveMenu(page)
    await page.clock.setFixedTime(new Date('2026-12-15T17:00:00Z'))
    await page.addInitScript({ content: installProbe })
    let release!: () => void
    const held = new Promise<void>(resolve => { release = resolve })
    const intercepted = new Set<string>()
    await page.route(/\.webp$|\/api\/photos\/[^/]+\/thumbnail$/, async route => {
      intercepted.add(route.request().url())
      await held
      await route.fallback()
    })
    await page.goto('/#' + section, { waitUntil: 'domcontentloaded' })
    const frame = page.locator('#' + section + ' .photo-frame:has(img)').first()
    const image = frame.locator('img')
    const candidates = () => image.evaluate((img: HTMLImageElement) => [
      img.src, ...img.srcset.split(',').filter(Boolean)
        .map(part => new URL(part.trim().split(' ')[0], location.href).href),
    ])
    const snapshot = () => image.evaluate((img: HTMLImageElement) => ({
      src: img.currentSrc || img.src, complete: img.complete, width: img.naturalWidth,
      frame: img.parentElement!.getBoundingClientRect().toJSON(),
      time: performance.now(), scrollY,
    }))
    let before, blocked
    try {
      await frame.waitFor({ state: 'attached' })
      await page.evaluate(async () => {
        window.clsProbe.mark('mounted')
        await document.fonts.ready
        window.clsProbe.mark('fonts-ready')
      })
      await frame.scrollIntoViewIfNeeded()
      await expect(frame.locator('.photo-skeleton')).toBeInViewport()
      const urls = await candidates()
      await expect.poll(() => urls.some(url => intercepted.has(url))).toBe(true)
      before = await snapshot()
      blocked = [...intercepted]
      expect(before.complete).toBe(false)
      await page.evaluate(() => window.clsProbe.mark('release'))
    } finally {
      release()
    }
    await expect(image).toHaveCSS('opacity', '1')
    const after = await snapshot()
    const report = await page.evaluate(async () => {
      window.clsProbe.mark('visible')
      await new Promise(resolve => requestAnimationFrame(() =>
        requestAnimationFrame(() => requestAnimationFrame(resolve))))
      return window.clsProbe.finish()
    })
    const cls = sessionMax(report.shifts)
    const details = { section, project: testInfo.project.name, cls, blocked, before, after, ...report }
    await testInfo.attach('cls-' + section, {
      body: JSON.stringify(details, null, 2), contentType: 'application/json',
    })
    testInfo.annotations.push({ type: 'CLS', description: String(cls) })
    expect(blocked).toContain(after.src)
    expect(before.width).toBe(0)
    expect(after.width).toBeGreaterThan(0)
    expect(after.frame.width).toBe(before.frame.width)
    expect(after.frame.height).toBe(before.frame.height)
    expect(cls).toBeLessThanOrEqual(0.1)
  })
}
