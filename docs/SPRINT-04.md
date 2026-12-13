# Sprint 4 · Productos y galería

Daniel aprobó las condiciones visuales el 12 de diciembre de 2026. La tarea 8 del Sprint 3 sigue pendiente por separado. En esta entrega se trabajan las siete primeras tareas del [roadmap](ROADMAP.md).

| Tarea y objetivo | Dependencias y alcance | Aceptación |
|---|---|---|
| 1. Registrar la decisión comercial | Respuesta de Daniel y cuatro referencias de Assets. Delimitar demostración y publicación. | Roadmap de ocho tareas, campos y ejemplos identificados, gestión futura delimitada. |
| 2. Completar la tarjeta | T1 y selector del Sprint 3. Mantener una ficha por producto. | Verificar formato COP, descripción, disponible y agotado entre franjas, detalles por teclado y omisión de datos sin confirmar. |
| 3. Mostrar el estado de la foto | T2 y referencias locales. Una sola foto opcional por ficha. | Comprobar carga, éxito, ausencia, fallo y sustitución sin cambiar la caja 4:3. Movimiento reducido sin animación. |

## Carta y demostración

Para publicar se requieren nombre, descripción breve, precio final en COP con impuestos incluidos y disponibilidad. La interfaz presenta el importe recibido sin calcular impuestos. Daniel valida alérgenos y opciones vegetarianas o veganas cuando correspondan. Los ingredientes detallados son opcionales. Un dato ausente no permite afirmar que un alimento esté libre de alérgenos.

La muestra mantiene las 13 fichas preliminares. El precio de $14.500 y la descripción del cheesecake son el ejemplo de Daniel. Las existencias de demostración no representan inventario. La ficha comercial y la muestra deben mantenerse separadas. Las imágenes de referencia no acreditan el aspecto del producto final.

Las cuatro referencias originales son PNG de 1448 × 1086. La carta usará el cheesecake (1) y el latte con croissant (2). El interior (3) y la preparación (4) se reservan para la galería. Sin fotos genéricas ni sustituciones automáticas. Debe poder cambiarse la foto sin recrear la ficha.

## Resultado de las tres primeras tareas

1. Se verificaron los ocho puntos del roadmap y las dimensiones de los cuatro originales. Los PNG se mantienen intactos en Assets.
2. [La muestra](../Frontend/src/data/menu-preview.ts) añade el ejemplo de Daniel y simula un latte agotado en todas sus franjas. [ProductCard](../Frontend/src/components/menu/ProductCard.tsx) formatea pesos colombianos y permite consultar las franjas mediante un desplegable nativo. Solo añade información alimentaria explícita. Las fichas incompletas omiten los campos pendientes. Se distinguen del modelo comercial que exige precio, descripción y existencias.
3. [Photo](../Frontend/src/components/Photo.tsx) comparte la misma caja 4:3 en los cuatro estados. El esqueleto pulsa únicamente durante la descarga. Con movimiento reducido permanece estático. La foto aparece en 200 ms o de inmediato con movimiento reducido. Cambiar la URL reinicia el estado incluso tras un error. Las dos copias WebP conservan las dimensiones y suman 325 384 bytes. Desde T7 también hay versiones pequeñas.

## Validación local

Desde Frontend se ejecutaron npm.cmd run lint, npm.cmd run build y npm.cmd run test:e2e. ESLint, TypeScript y Vite pasaron. Se usaron las dependencias existentes. Chromium pasó 32 pruebas en T2 y 36 en T3 a 320, 390, 768 y 1440 px. Las [pruebas de productos](../Frontend/tests/productos.spec.ts) controlan la descarga, fuerzan un error y comparan geometría antes y después. Se revisaron capturas del cheesecake a 1440 y el latte a 390.

El primer intento de Playwright no pudo acceder al navegador en el entorno aislado. Se detuvo el servidor de esa ejecución que ocupaba 4173 y se repitió la suite con acceso a Chromium. En un ensayo adicional se corrigió la importación de React DOM del propio ensayo. La secuencia error, foto, ausencia y foto mantuvo 320 × 240 px en la misma ficha. Se comprobaron los campos alimentarios con datos sintéticos aislados. No se midió el CLS global ni se ensayó en teléfonos físicos.

El verificador de diseño terminó con `GATE: OPEN 28 (rounds used up)`, siete advertencias y cero exenciones. Hallazgos por regla en la página completa, incluidos portada, selector y filas incompletas de la cuadrícula de tres columnas.

hero-fill (1), overlap-text (1), no-visual (1), cta (2), copy-headline (1), copy-fact (1), copy-headings (1), off-grid (1), moment-none (1), hero-screen (2), section-height (3), section-air (2), one-section (2), container-edges (6), row-lines (2), container (1).

Las comprobaciones funcionales no cierran la revisión visual. Se mantiene la composición de la portada y el selector del sprint anterior. Quedan para revisión las sugerencias de textos, acciones, alineación y espaciado.

## Tareas 4 a 7 completadas

| Objetivo | Dependencia y alcance | Comprobación |
|---|---|---|
| 4. Galería adaptable | T3 y cuatro referencias locales. Enlace #galeria, una columna hasta 38rem y dos desde ese ancho. | Cuatro fotografías 4:3 sin desborde a 320, 390, 768 y 1440 px. |
| 5. Filtros y destacados | T4. Agrupar según las categorías de Daniel. | Todas devuelve cuatro resultados. Cada filtro visible devuelve su foto. Equipo y eventos se omiten. El salón figura primero como destacado provisional. |
| 6. Ampliación accesible | T5. Diálogo nativo que conserva el filtro y permite recorrer su selección. | Enter abre. Flechas y botones recorren las fotos. Escape cierra y devuelve el foco. En una sola foto se omiten anterior y siguiente. Se probó el cierre táctil y el zoom. |
| 7. Reducir transferencia y desplazamientos | T3 y T6. Carga diferida, WebP adaptable y movimiento reducido. | Las medidas locales de CLS cumplen el objetivo de 0,1 y la sustitución del esqueleto conserva la caja. |

[Galería](../Frontend/src/components/gallery/Gallery.tsx) obtiene fotos y categorías de [datos locales](../Frontend/src/data/gallery.ts). El marcado de destacada conserva el orden relativo dentro de cada grupo. Los títulos, categorías individuales y la elección del salón son propuestas de demostración. La [ampliación](../Frontend/src/components/gallery/PhotoViewer.tsx) usa dialog sin reproducción automática. La primera prueba a 320 px dejó solo 280 px de foto. Se quitaron márgenes laterales en móvil y se verificó que el zoom 2× permite recorrer 640 px. Con zoom activo se puede enfocar la imagen para desplazarla con las flechas.

[Photo](../Frontend/src/components/Photo.tsx) comparte la reserva 4:3, los estados y el estilo entre galería y productos. Las cuatro [miniaturas](../Frontend/src/data/thumbnails.ts) suman 189 702 bytes frente a 640 830 bytes de las cuatro imágenes grandes. Los originales PNG quedan intactos. El navegador selecciona según ancho y densidad. El visor solicita la versión grande al abrirse. No se añadieron paquetes.

### Verificación de T4 a T7

En Frontend pasaron npm.cmd run lint, npm.cmd run build y npm.cmd run test:e2e con 40 pruebas en Chromium. Se adaptó el recorrido de teclado de inicio para incluir Galería. Se comprobaron además filtros, visor, interacción táctil emulada y geometría con ensayos locales de Playwright independientes de la suite. La automatización permanente de estos recorridos y el cierre quedan para T8.

Se abrió /#galeria en la compilación de producción con 900 px de alto y densidad 1. Se retuvieron las respuestas WebP hasta después de cargar las fuentes y esperar 700 ms. PerformanceObserver registró un solo desplazamiento sin interacción por ancho durante la carga inicial. Ninguno se produjo al liberar las imágenes. Se compararon también las coordenadas y dimensiones de las cajas.

| Ancho | CLS local | Desplazamiento al cargar las fotos | Movimiento del filtro al elegir Bebidas |
|---|---|---|---|
| 320 px | 0,000034 | 0 | 0 px |
| 390 px, movimiento reducido | 0,000758 | 0 | 0 px |
| 768 px | 0,036858 | 0 | 0 px |
| 1440 px | 0,019245 | 0 | 0 px |

Se revisaron capturas de escritorio y móvil. Las mediciones son de laboratorio en Chromium. Faltan datos de campo y dispositivos físicos. El verificador de diseño agotó sus rondas en la entrega anterior. No se repitió esa evaluación ni se cerraron sus observaciones.

## Galería y alcance posterior

Se estiman 24 fotos iniciales entre platos y postres (8), bebidas (4), instalaciones (6), preparación (4) y equipo (2). Eventos especiales empieza sin fotos. Mostrar Todas y solo categorías con contenido, permitir destacados y ampliación accesible sin avance automático. Títulos y descripciones opcionales. Priorizar teléfonos con conexiones lentas, transiciones de 200 ms y CLS objetivo ≤ 0,1.

Daniel solicita alta, sustitución, retiro, orden, categorías, títulos, descripciones y destacados con borrador, vista previa y publicación. Evaluar contratos en S7, publicación en S8, editor en S9 y archivos en S10. Antes de asumir cambios importantes de coste o plazo, comunicarlos a Daniel. Los filtros de edición y el recorte se aplazan para después del MVP.
