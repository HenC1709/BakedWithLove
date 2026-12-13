# Sprint 4 · Productos y galería

Daniel aprobó las condiciones visuales el 12 de diciembre de 2026. La tarea 8 del Sprint 3 sigue pendiente por separado. En esta entrega se trabajan solo las tres primeras tareas del [roadmap](ROADMAP.md).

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
3. [ProductPhoto](../Frontend/src/components/menu/ProductPhoto.tsx) comparte la misma caja 4:3 en los cuatro estados. El esqueleto pulsa únicamente durante la descarga. Con movimiento reducido permanece estático. La foto aparece en 200 ms o de inmediato con movimiento reducido. Cambiar la URL reinicia el estado incluso tras un error. Las dos copias WebP conservan las dimensiones y suman 325 384 bytes. Vite incluye solo estas copias en la compilación.

## Validación local

Desde Frontend se ejecutaron npm.cmd run lint, npm.cmd run build y npm.cmd run test:e2e. ESLint, TypeScript y Vite pasaron. Se usaron las dependencias existentes. Chromium pasó 32 pruebas en T2 y 36 en T3 a 320, 390, 768 y 1440 px. Las [pruebas de productos](../Frontend/tests/productos.spec.ts) controlan la descarga, fuerzan un error y comparan geometría antes y después. Se revisaron capturas del cheesecake a 1440 y el latte a 390.

El primer intento de Playwright no pudo acceder al navegador en el entorno aislado. Se detuvo el servidor de esa ejecución que ocupaba 4173 y se repitió la suite con acceso a Chromium. En un ensayo adicional se corrigió la importación de React DOM del propio ensayo. La secuencia error, foto, ausencia y foto mantuvo 320 × 240 px en la misma ficha. Se comprobaron los campos alimentarios con datos sintéticos aislados. No se midió el CLS global ni se ensayó en teléfonos físicos.

El verificador de diseño terminó con `GATE: OPEN 28 (rounds used up)`, siete advertencias y cero exenciones. Hallazgos por regla en la página completa, incluidos portada, selector y filas incompletas de la cuadrícula de tres columnas.

hero-fill (1), overlap-text (1), no-visual (1), cta (2), copy-headline (1), copy-fact (1), copy-headings (1), off-grid (1), moment-none (1), hero-screen (2), section-height (3), section-air (2), one-section (2), container-edges (6), row-lines (2), container (1).

Las comprobaciones funcionales no cierran la revisión visual. Se mantiene la composición de la portada y el selector del sprint anterior. Quedan para revisión las sugerencias de textos, acciones, alineación y espaciado.

## Galería y alcance posterior

Se estiman 24 fotos iniciales entre platos y postres (8), bebidas (4), instalaciones (6), preparación (4) y equipo (2). Eventos especiales empieza sin fotos. Mostrar Todas y solo categorías con contenido, permitir destacados y ampliación accesible sin avance automático. Títulos y descripciones opcionales. Priorizar teléfonos con conexiones lentas, transiciones de 200 ms y CLS objetivo ≤ 0,1.

Daniel solicita alta, sustitución, retiro, orden, categorías, títulos, descripciones y destacados con borrador, vista previa y publicación. Evaluar contratos en S7, publicación en S8, editor en S9 y archivos en S10. Antes de asumir cambios importantes de coste o plazo, comunicarlos a Daniel. Los filtros de edición y el recorte se aplazan para después del MVP.
