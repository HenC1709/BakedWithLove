/** Las fotos del archivo familiar se incorporarán cuando Daniel las seleccione. */
type Milestone = {
  id: string
  year: number
  title: string
  text: string
  photo?: { src: string; alt: string }
}

export const milestones: Milestone[] = [
  {
    id: 'encargos', year: 2021, title: 'Los primeros encargos',
    text: 'En septiembre empezamos a preparar brownies, cheesecakes y tortas en la cocina de casa.',
  },
  {
    id: 'local', year: 2022, title: 'Abrimos nuestro primer local',
    text: 'La acogida de aquellos postres nos animó a abrir las puertas de BakedWithLove.',
  },
  {
    id: 'cafe', year: 2023, title: 'Las mañanas de café',
    text: 'Con nuestra primera máquina de espresso llegaron el café de especialidad y los desayunos artesanales.',
  },
  {
    id: 'ampliacion', year: 2024, title: 'Una mesa para el almuerzo',
    text: 'Ampliamos el local y empezamos a servir almuerzos gourmet.',
  },
  {
    id: 'equipo', year: 2025, title: 'Una carta renovada',
    text: 'Con el equipo ya consolidado, renovamos la selección de platos y postres.',
  },
  {
    id: 'web', year: 2026, title: 'La carta llega a la web',
    text: 'Empezamos a construir esta página para que puedas consultar la carta antes de venir.',
  },
]

export const vision = 'Queremos que en la región nos conozcan por la repostería artesanal, la cocina y el trato cercano. Para crecer con responsabilidad y conservar el carácter familiar del café, queremos formar a nuestro equipo y apoyar a los proveedores locales.'
