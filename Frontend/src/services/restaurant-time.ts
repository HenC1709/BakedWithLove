export const restaurantTimeZone = 'America/Bogota'

const formatter = new Intl.DateTimeFormat('en-CA', {
  timeZone: restaurantTimeZone,
  year: 'numeric',
  month: '2-digit',
  day: '2-digit',
  hour: '2-digit',
  minute: '2-digit',
  hourCycle: 'h23',
})

/** La fecha y la hora pertenecen al mismo instante, incluso al cambiar de día en Colombia. */
export function getRestaurantTime(instant = new Date()) {
  const parts = Object.fromEntries(
    formatter.formatToParts(instant).map(({ type, value }) => [type, value]),
  )
  const date = `${parts.year}-${parts.month}-${parts.day}`

  return {
    date,
    weekday: new Date(date).getUTCDay(),
    time: `${parts.hour}:${parts.minute}`,
  }
}
