import { useEffect, useState } from 'react'
import { optionalServices } from '../data/optional-services'
import { activateOptionalServices, type ConsentDecision } from './consent'

const key = 'bakedwithlove.consent.v1'
const scope = JSON.stringify(optionalServices.map(({ name, purpose }) => [name, purpose]))
export type Choice = Exclude<ConsentDecision, 'pending'>

/** Un cambio de proveedor o finalidad invalida la decisión previa. */
function readDecision(): ConsentDecision {
  if (!optionalServices.length) return 'pending'
  try {
    const stored = JSON.parse(localStorage.getItem(key) ?? 'null')
    if (stored?.scope === scope && ['accepted', 'rejected'].includes(stored.choice)) {
      return stored.choice
    }
  } catch {
    return 'pending'
  }
  return 'pending'
}

/** Solo se activan servicios con una aceptación que el navegador haya podido guardar. */
export function useConsent() {
  const [decision, setDecision] = useState(readDecision)
  const [storageError, setStorageError] = useState(false)

  useEffect(() => activateOptionalServices(optionalServices, decision), [decision])

  useEffect(() => {
    if (!optionalServices.length) return
    function sync(event: StorageEvent) {
      if (event.key === null || event.key === key) setDecision(readDecision())
    }
    window.addEventListener('storage', sync)
    return () => window.removeEventListener('storage', sync)
  }, [])

  function choose(choice: Choice) {
    try {
      localStorage.setItem(key, JSON.stringify({ scope, choice }))
      if (readDecision() !== choice) throw new Error('No se pudo verificar la preferencia')
      setStorageError(false)
      setDecision(choice)
    } catch {
      setStorageError(true)
      setDecision('rejected')
      try {
        localStorage.removeItem(key)
      } catch {
        // El navegador también puede impedir borrar la decisión anterior.
      }
    }
  }

  return { decision, storageError, choose }
}
