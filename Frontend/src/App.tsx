import { Introduction } from './components/Introduction'
import { SiteFooter } from './components/SiteFooter'
import { SiteHeader } from './components/SiteHeader'
import { MenuSection } from './components/menu/MenuSection'
import { Gallery } from './components/gallery/Gallery'
import { Story } from './components/Story'
import { Contact } from './components/Contact'
import { ConsentBanner } from './components/ConsentBanner'
import { optionalServices } from './data/optional-services'
import { useConsent, type Choice } from './services/useConsent'
import { useEffect, useState } from 'react'

export function App() {
  const { decision, choose, storageError } = useConsent()
  const [reviewing, setReviewing] = useState(false)

  useEffect(() => {
    // En una carga directa el navegador puede buscar el ancla antes de que React la monte.
    const target = document.getElementById(location.hash.slice(1))
    if (target?.matches('[tabindex="-1"]')) {
      target.focus({ preventScroll: true })
      target.scrollIntoView()
    }
  }, [])

  function decide(choice: Choice) {
    choose(choice)
    setReviewing(false)
    document.getElementById(reviewing ? 'preferences' : 'inicio')?.focus()
  }

  return (
    <div className="site">
      <SiteHeader />
      <main id="contenido" tabIndex={-1}>
        {optionalServices.length > 0 && (decision === 'pending' || reviewing) && (
          <ConsentBanner decision={decision} decide={decide} />
        )}
        {storageError && (
          <p role="alert">No pudimos guardar tu decisión. Los servicios opcionales quedan desactivados
            en esta visita. Revisa el almacenamiento del navegador para borrar permisos anteriores.</p>
        )}
        <Introduction />
        <MenuSection />
        <Gallery />
        <Story />
        <Contact />
      </main>
      <SiteFooter onPreferences={optionalServices.length ? () => setReviewing(true) : undefined} />
    </div>
  )
}
