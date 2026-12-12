/** El nombre en texto conserva la identidad mientras se define el logotipo. */
export function SiteHeader() {
  return (
    <header className="site-header" id="cabecera" tabIndex={-1}>
      <a className="skip-link" href="#contenido">Saltar al contenido</a>
      <nav aria-label="Principal">
        <a className="brand" href="#inicio" aria-label="BakedWithLove, inicio">
          BakedWith<span>Love</span>
        </a>
      </nav>
      <span className="business-type">Café-restaurante</span>
    </header>
  )
}
