import { Introduction } from './components/Introduction'
import { SiteFooter } from './components/SiteFooter'
import { SiteHeader } from './components/SiteHeader'

export function App() {
  return (
    <div className="site">
      <SiteHeader />
      <main id="contenido" tabIndex={-1}>
        <Introduction />
      </main>
      <SiteFooter />
    </div>
  )
}
