export type ConsentDecision = 'pending' | 'accepted' | 'rejected'

export type OptionalService = Readonly<{
  name: string
  purpose: string
  /** Cargar aquí el código opcional y devolver la función que lo desactiva. */
  start: () => () => void
}>

/** Una integración fallida no debe interrumpir la carta ni impedir otras limpiezas. */
export function activateOptionalServices(
  services: readonly OptionalService[],
  decision: ConsentDecision,
) {
  if (decision !== 'accepted') return

  const stops: Array<() => void> = []
  for (const service of services) {
    try {
      stops.push(service.start())
    } catch {
      console.error('No se pudo iniciar el servicio opcional', service.name)
    }
  }

  return () => {
    for (const stop of stops) {
      try {
        stop()
      } catch {
        console.error('No se pudo detener un servicio opcional')
      }
    }
  }
}
