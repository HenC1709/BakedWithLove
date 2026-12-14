import { describe, expect, it } from 'vitest'
import type { ScheduleExceptions } from '../../src/data/business-hours'
import { getBusinessHours } from '../../src/services/business-hours'
import { getActiveSlot } from '../../src/services/menu-schedule'
import { getRestaurantTime } from '../../src/services/restaurant-time'

const monday = '2026-12-14'
const tuesday = '2026-12-15'
const friday = '2026-12-18'
const sunday = '2026-12-20'

function bogota(date: string, time: string) {
  return new Date(`${date}T${time}:00-05:00`)
}

describe('Apertura y cortes en Colombia', () => {
  it.each([
    [monday, '12:00', null],
    [tuesday, '07:59', null],
    [tuesday, '08:00', 'morning'],
    [tuesday, '11:29', 'morning'],
    [tuesday, '11:30', 'midday'],
    [tuesday, '14:59', 'midday'],
    [tuesday, '15:00', 'afternoon'],
    [tuesday, '18:59', 'afternoon'],
    [tuesday, '19:00', null],
    [friday, '19:59', 'afternoon'],
    [friday, '20:00', null],
    ['2026-12-19', '19:59', 'afternoon'],
    [sunday, '08:59', null],
    [sunday, '09:00', 'morning'],
    [sunday, '17:59', 'afternoon'],
    [sunday, '18:00', null],
  ] as const)('%s a las %s devuelve %s', (date, time, slot) => {
    expect(getActiveSlot(bogota(date, time))).toBe(slot)
  })

  it('cambia de año con la medianoche de Bogotá aunque UTC ya sea enero', () => {
    const before = new Date('2027-01-01T04:59:59Z')
    const after = new Date('2027-01-01T05:00:00Z')
    expect(getRestaurantTime(before)).toEqual({ date: '2026-12-31', time: '23:59', weekday: 4 })
    expect(getRestaurantTime(after)).toEqual({ date: '2027-01-01', time: '00:00', weekday: 5 })
    const special = { '2026-12-31': null, '2027-01-01': { opens: '00:00', closes: '12:00' } }
    expect(getActiveSlot(before, special)).toBeNull()
    expect(getActiveSlot(after, special)).toBe('morning')
  })
})

describe('Excepciones de una fecha', () => {
  it('el cierre completo prevalece y al día siguiente vuelve el horario habitual', () => {
    const exceptions = { [friday]: null }
    expect(getActiveSlot(bogota(friday, '10:00'), exceptions)).toBeNull()
    expect(getActiveSlot(bogota('2026-12-19', '08:00'), exceptions)).toBe('morning')
  })

  it('permite abrir un lunes y desplazar los dos cortes sin afectar al martes', () => {
    const exceptions = {
      [monday]: { opens: '10:00', closes: '18:00', middayStarts: '12:00', afternoonStarts: '16:00' },
    }
    expect(getActiveSlot(bogota(monday, '09:59'), exceptions)).toBeNull()
    expect(getActiveSlot(bogota(monday, '11:30'), exceptions)).toBe('morning')
    expect(getActiveSlot(bogota(monday, '15:30'), exceptions)).toBe('midday')
    expect(getActiveSlot(bogota(monday, '16:00'), exceptions)).toBe('afternoon')
    expect(getActiveSlot(bogota(tuesday, '15:30'), exceptions)).toBe('afternoon')
  })

  it('un solo corte puede cambiar sin reemplazar la apertura habitual', () => {
    const exceptions = { [friday]: { afternoonStarts: '16:00' } }
    expect(getActiveSlot(bogota(friday, '15:59'), exceptions)).toBe('midday')
    expect(getActiveSlot(bogota(friday, '19:59'), exceptions)).toBe('afternoon')
  })

  it.each(['14:00', '15:00'])('un cierre a las %s prevalece sobre la tarde', closes => {
    const exceptions = { [tuesday]: { opens: '08:00', closes } }
    expect(getActiveSlot(bogota(tuesday, '13:59'), exceptions)).toBe('midday')
    expect(getActiveSlot(bogota(tuesday, closes), exceptions)).toBeNull()
    expect(getActiveSlot(bogota(tuesday, '15:30'), exceptions)).toBeNull()
  })

  it.each([
    [monday, { middayStarts: '12:00' }],
    [tuesday, { opens: '08:00' }],
    [tuesday, { closes: '18:00' }],
    [tuesday, { opens: '08:00', closes: '08:00' }],
    [tuesday, { opens: '20:00', closes: '10:00' }],
    [tuesday, { opens: '8:00', closes: '20:00' }],
    [tuesday, { opens: '08:00', closes: '24:00' }],
    [tuesday, { middayStarts: '11:60' }],
    [tuesday, { middayStarts: '15:00' }],
    [tuesday, { middayStarts: '16:00', afternoonStarts: '15:00' }],
  ] as const)('rechaza límites inválidos para %s %j', (date, value) => {
    // Simula también pares incompletos que el tipo de TypeScript ya impediría crear.
    const exceptions = { [date]: value } as ScheduleExceptions
    expect(() => getBusinessHours(bogota(date, '12:00'), exceptions)).toThrow(RangeError)
  })
})
