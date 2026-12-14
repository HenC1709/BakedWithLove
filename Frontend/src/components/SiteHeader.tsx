/** El nombre en texto conserva la identidad mientras se define el logotipo. */
export function SiteHeader() {
  return (
    <header className="site-header" id="cabecera" tabIndex={-1}>
      <a className="skip-link" href="#contenido">Saltar al contenido</a>
      <nav aria-label="Principal">
        <a className="brand" href="#inicio" aria-label="BakedWithLove, inicio">
          BakedWith<span>Love</span>
        </a>
        <div className="site-links">
          <a className="menu-link" href="#carta">Nuestra carta</a>
          <a className="menu-link" href="#galeria">Galería</a>
          <a className="menu-link" href="#historia">Nuestra historia</a>
          <a className="menu-link" href="#contacto">Contacto</a>
        </div>
      </nav>
    </header>
  )
}
