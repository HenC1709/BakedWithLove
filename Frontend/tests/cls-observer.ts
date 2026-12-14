type Shift = PerformanceEntry & {
  value: number
  hadRecentInput: boolean
  sources: { node: Node | null; previousRect: DOMRectReadOnly; currentRect: DOMRectReadOnly }[]
}

declare global {
  interface Window {
    clsProbe: ReturnType<typeof createProbe>
  }
}

function createProbe() {
  if (!PerformanceObserver.supportedEntryTypes.includes('layout-shift')) {
    throw new Error('El navegador no admite la medición de CLS')
  }
  function identify(node: Node | null) {
    const path = []
    let el = node instanceof Element ? node : node?.parentElement
    while (el) {
      if (el.id) {
        path.unshift('#' + el.id)
        break
      }
      const index = el.parentElement ? Array.from(el.parentElement.children).indexOf(el) + 1 : 1
      const classes = Array.from(el.classList, name => '.' + CSS.escape(name)).join('')
      path.unshift(el.localName + classes + ':nth-child(' + index + ')')
      el = el.parentElement
    }
    return path.join(' > ')
  }

  function describe({ startTime, value, hadRecentInput, sources }: Shift) {
    return {
      startTime, value, hadRecentInput,
      sources: sources.map(({ node, previousRect, currentRect }) => ({
        node: identify(node), previousRect: previousRect.toJSON(), currentRect: currentRect.toJSON(),
      })),
    }
  }

  const shifts: ReturnType<typeof describe>[] = []
  const events: { name: string; time: number; scrollY: number; fonts: string }[] = []
  function mark(name: string) {
    events.push({ name, time: performance.now(), scrollY, fonts: document.fonts.status })
  }
  for (const name of ['scroll', 'DOMContentLoaded', 'focusin']) {
    document.addEventListener(name, () => mark(name))
  }
  for (const name of ['loading', 'loadingdone', 'loadingerror']) {
    document.fonts.addEventListener(name, () => mark(name))
  }
  function record(entries: PerformanceEntry[]) {
    shifts.push(...(entries as Shift[]).map(describe))
  }
  const observer = new PerformanceObserver(list => record(list.getEntries()))
  observer.observe({ type: 'layout-shift', buffered: true })

  return {
    mark,
    finish() {
      record(observer.takeRecords())
      observer.disconnect()
      const fonts = Array.from(document.fonts, f => [f.family, f.style, f.status])
      const resources = performance.getEntriesByType('resource')
        .filter(e => /\.(webp|woff2)$/.test(e.name))
        .map(e => ({ url: e.name, start: e.startTime, end: e.startTime + e.duration }))
      return { events, shifts, fonts, resources }
    },
  }
}

export const installProbe = `window.clsProbe = (${createProbe.toString()})()`

export function sessionMax(shifts: Pick<Shift, 'startTime' | 'value' | 'hadRecentInput'>[]) {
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
}
