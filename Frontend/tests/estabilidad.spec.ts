import { expect, test } from '@playwright/test'

for (const section of ['carta', 'galeria']) {
  test(`CLS durante la carga de ${section} con imágenes retenidas`, async ({ page }, testInfo) => {
    await page.clock.setFixedTime(new Date('2026-12-15T17:00:00Z'))
    let release!: () => void
    const held = new Promise<void>(resolve => { release = resolve })
    await page.route('**/*.webp', async route => {
      await held
      await route.continue()
    })
    await page.goto('/#' + section, { waitUntil: 'domcontentloaded' })
    const frame = page.locator('#' + section + ' .photo-frame:has(img)').first()
    try {
      await page.evaluate(() => document.fonts.ready)
      await frame.scrollIntoViewIfNeeded()
      await expect(frame.locator('.photo-skeleton')).toBeInViewport()
    } finally {
      release()
    }
    await expect(frame.locator('img')).toHaveCSS('opacity', '1')

    const cls = await page.evaluate(async () => {
      await new Promise(resolve => requestAnimationFrame(() => requestAnimationFrame(resolve)))
      type Shift = PerformanceEntry & { hadRecentInput: boolean; value: number }
      const shifts = await new Promise<Shift[]>(resolve => {
        const entries: Shift[] = []
        const observer = new PerformanceObserver(list => entries.push(...list.getEntries() as Shift[]))
        observer.observe({ type: 'layout-shift', buffered: true })
        requestAnimationFrame(() => {
          entries.push(...observer.takeRecords() as Shift[])
          observer.disconnect()
          resolve(entries)
        })
      })
      // Máxima suma en ventanas de hasta 5 s, separadas por pausas de al menos 1 s.
      let start = 0, last = 0, sum = 0, max = 0
      for (const { hadRecentInput, startTime, value } of shifts) {
        if (hadRecentInput) continue
        if (!sum || startTime - last >= 1000 || startTime - start >= 5000) {
          start = startTime
          sum = 0
        }
        last = startTime
        sum += value
        max = Math.max(max, sum)
      }
      return max
    })
    testInfo.annotations.push({ type: 'CLS', description: String(cls) })
    expect(cls).toBeLessThanOrEqual(0.1)
  })
}
