export type OpeningHours = Readonly<{
  opens: string
  closes: string
}>

export const serviceChanges = {
  middayStarts: '11:30',
  afternoonStarts: '15:00',
} as const

type SpecialHours = {
  middayStarts?: string
  afternoonStarts?: string
} & (OpeningHours | { opens?: never; closes?: never })

/** Clave YYYY-MM-DD de Colombia. null indica cierre completo, incluso en un día laborable. */
export type ScheduleExceptions = Readonly<Record<string, SpecialHours | null>>

// El índice coincide con getUTCDay(), que comienza en domingo.
export const weeklyHours: readonly (OpeningHours | null)[] = [
  { opens: '09:00', closes: '18:00' },
  null,
  { opens: '08:00', closes: '19:00' },
  { opens: '08:00', closes: '19:00' },
  { opens: '08:00', closes: '19:00' },
  { opens: '08:00', closes: '20:00' },
  { opens: '08:00', closes: '20:00' },
]
