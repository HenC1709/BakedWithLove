import salon from '../assets/salon.webp'
import cheesecake from '../assets/cheesecake.webp'
import latte from '../assets/latte.webp'
import prep from '../assets/preparacion.webp'

export const categories = [
  'Platos y postres', 'Bebidas', 'Instalaciones', 'Procesos de preparación',
  'Equipo de trabajo', 'Eventos especiales',
] as const

export type GalleryPhoto = {
  src: string
  alt: string
  category: typeof categories[number]
  title?: string
  description?: string
  featured?: boolean
}

/** Las cuatro referencias ilustran la maqueta hasta que Daniel apruebe las fotos. */
export const gallery: GalleryPhoto[] = [
  {
    src: salon, category: 'Instalaciones', title: 'El salón', featured: true,
    alt: 'Mesas de madera junto al ventanal y vitrina de pastelería al fondo',
  },
  {
    src: cheesecake, category: 'Platos y postres', title: 'Cheesecake de frutos rojos',
    alt: 'Porción de cheesecake con fresas, moras y arándanos',
  },
  {
    src: prep, category: 'Procesos de preparación', title: 'Amasado a mano',
    alt: 'Manos trabajando la masa junto a una tarta de frutas',
  },
  {
    src: latte, category: 'Bebidas', title: 'Latte y croissant',
    alt: 'Taza de café con una hoja dibujada en la espuma y un croissant al lado',
  },
]
