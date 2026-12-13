import salon from '../assets/salon.webp'
import cheesecake from '../assets/cheesecake.webp'
import latte from '../assets/latte.webp'
import prep from '../assets/preparacion.webp'
import smallSalon from '../assets/salon-640.webp'
import smallCake from '../assets/cheesecake-640.webp'
import smallLatte from '../assets/latte-640.webp'
import smallPrep from '../assets/preparacion-640.webp'

/** La carta y la galería comparten las mismas URL para reutilizar la caché. */
export const thumbnails = new Map([
  [salon, smallSalon], [cheesecake, smallCake], [latte, smallLatte], [prep, smallPrep],
])
