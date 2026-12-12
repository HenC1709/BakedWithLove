/** Presenta las franjas sin atribuir al local un horario de apertura. */
export function Introduction() {
  return (
    <section id="inicio" className="intro" aria-labelledby="intro-title" tabIndex={-1}>
      <span className="business-type">Café-restaurante</span>
      <h1 id="intro-title">De la mañana <span>a la tarde</span></h1>
      <p>
        Por la mañana, desayunos y postres. Al mediodía, almuerzos gourmet.
        Por la tarde, postres y bebidas para acompañarlos.
      </p>
    </section>
  )
}
