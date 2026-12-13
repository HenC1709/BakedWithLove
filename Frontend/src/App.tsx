import { Introduction } from './components/Introduction'
import { SiteFooter } from './components/SiteFooter'
import { SiteHeader } from './components/SiteHeader'
import { MenuSection } from './components/menu/MenuSection'
import { Gallery } from './components/gallery/Gallery'
import { Story } from './components/Story'
import { Contact } from './components/Contact'

export function App() {
  return (
    <div className="site">
      <SiteHeader />
      <main id="contenido" tabIndex={-1}>
        <Introduction />
        <MenuSection />
        <Gallery />
        <Story />
        <Contact />
      </main>
      <SiteFooter />
    </div>
  )
}
