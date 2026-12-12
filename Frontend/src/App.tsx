import { Introduction } from './components/Introduction'
import { SiteFooter } from './components/SiteFooter'
import { SiteHeader } from './components/SiteHeader'
import { MenuSection } from './components/menu/MenuSection'

export function App() {
  return (
    <div className="site">
      <SiteHeader />
      <main id="contenido" tabIndex={-1}>
        <Introduction />
        <MenuSection />
      </main>
      <SiteFooter />
    </div>
  )
}
