import { expect, it } from 'vitest'
import { sessionMax } from '../cls-observer'

function shift(startTime: number, value = 0.04, hadRecentInput = false) {
  return { startTime, value, hadRecentInput }
}

it('suma desplazamientos a 999 ms y abre otra ventana a 1000 ms', () => {
  expect(sessionMax([shift(0), shift(999), shift(1999)])).toBeCloseTo(0.08)
})

it('a los 5000 ms inicia otra ventana aunque no haya pausa', () => {
  const entries = [0, 900, 1800, 2700, 3600, 4500, 4999, 5000].map(t => shift(t))
  expect(sessionMax(entries)).toBeCloseTo(0.28)
})

it('una interacción reciente no suma ni prolonga la sesión anterior', () => {
  expect(sessionMax([shift(0), shift(800, 1, true), shift(1200, 0.09)])).toBe(0.09)
  expect(sessionMax([])).toBe(0)
})
