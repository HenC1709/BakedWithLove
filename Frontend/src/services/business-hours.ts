import { serviceChanges, weeklyHours, type ScheduleExceptions } from '../data/business-hours'
import { getRestaurantTime } from './restaurant-time'

const clockFormat = /^([01]\d|2[0-3]):[0-5]\d$/

/** Permite consultar un instante directamente sin conocer la zona horaria del visitante. */
export function getBusinessHours(instant: Date, exceptions: ScheduleExceptions = {}) {
  return hoursForDay(getRestaurantTime(instant), exceptions)
}

/** Los cortes pueden quedar fuera de una jornada reducida. */
export function hoursForDay({ date, weekday }: ReturnType<typeof getRestaurantTime>, exceptions: ScheduleExceptions) {
  const special = exceptions[date]
  if (special === null) return null

  if ((special?.opens === undefined) !== (special?.closes === undefined)) {
    throw new RangeError(`Indica la apertura y el cierre juntos para ${date}.`)
  }
  const hours = special?.opens !== undefined ? special : weeklyHours[weekday]
  if (!hours) {
    if (special) throw new RangeError(`Para abrir el ${date} se requiere un horario de apertura y cierre.`)
    return null
  }

  const { opens, closes } = hours
  const middayStarts = special?.middayStarts ?? serviceChanges.middayStarts
  const afternoonStarts = special?.afternoonStarts ?? serviceChanges.afternoonStarts

  if (![opens, closes, middayStarts, afternoonStarts].every(time => clockFormat.test(time))) {
    throw new RangeError(`Horario inválido para ${date}. Usa HH:mm en formato de 24 horas.`)
  }
  if (opens >= closes || middayStarts >= afternoonStarts) {
    throw new RangeError(`Los límites del horario de ${date} deben estar en orden creciente.`)
  }

  return { opens, closes, middayStarts, afternoonStarts }
}
