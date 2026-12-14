import type { ScheduleExceptions } from '../data/business-hours'
import { hoursForDay } from './business-hours'
import { getRestaurantTime } from './restaurant-time'

export type TimeSlot = 'morning' | 'midday' | 'afternoon'

/** El cierre prevalece sobre los cortes, incluso si coincide con el inicio de una franja. */
export function getActiveSlot(
  instant = new Date(),
  exceptions: ScheduleExceptions = {},
): TimeSlot | null {
  const local = getRestaurantTime(instant)
  const hours = hoursForDay(local, exceptions)
  if (!hours) return null

  const { time } = local
  if (time < hours.opens || time >= hours.closes) return null
  if (time < hours.middayStarts) return 'morning'
  if (time < hours.afternoonStarts) return 'midday'
  return 'afternoon'
}

/** Notifica el estado inicial y sus cambios. La suscripción se cancela al desmontar la vista. */
export function watchActiveSlot(
  onChange: (slot: TimeSlot | null) => void,
  exceptions: ScheduleExceptions = {},
) {
  let previous: TimeSlot | null | undefined
  let timer: number

  function refresh() {
    window.clearTimeout(timer)
    const now = new Date()
    const slot = getActiveSlot(now, exceptions)
    timer = window.setTimeout(refresh, 60_000 - now.getTime() % 60_000)
    if (slot !== previous) {
      previous = slot
      onChange(slot)
    }
  }

  function handleVisibility() {
    if (document.hidden) window.clearTimeout(timer)
    else refresh()
  }

  refresh()
  document.addEventListener('visibilitychange', handleVisibility)
  return () => {
    window.clearTimeout(timer)
    document.removeEventListener('visibilitychange', handleVisibility)
  }
}
