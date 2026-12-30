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
