# Validación de la interfaz

## Sprint 1 · Muestra tipográfica

El alcance es el montaje estático de React. El [sistema editorial](DESIGN.md) explica las decisiones. PASS indica conformidad dentro de este alcance. La validación de la web comercial corresponde a entregas posteriores.

## Antislop · Requisitos básicos

- R-02 PASS. Texto breve sin rayas largas.
- R-03 PASS. El ancho de documento coincide con 320, 390, 768, 820, 1024 y 1440 px en Chrome.
- R-17 PASS. La vista carece de estadísticas.
- R-18 PASS. Se omitieron testimonios.
- R-23 PASS. Nombre en texto provisional sin logotipo ni activos inventados.
- R-24 PASS. Cero enlaces sin destino.
- R-25 PASS. Contraste mínimo calculado de 5,33 a 1 en reposo.
- R-26 PASS. El DOM contiene cero controles.
- R-27 N/A. La muestra no consume datos.
- R-28 N/A. Sin preguntas frecuentes.
- R-32 PASS. Tab mostró un contorno de 3 px en un botón temporal de prueba, retirado del DOM.
- R-33 PASS. Estilos escritos directamente en los archivos fuente.
- R-34 N/A. Tema claro fijo.
- R-35 PASS. Build ejecutado y consola final sin errores. Recorrido de clics vacío por ausencia de controles.
- R-36 PASS. Sin afirmaciones de cumplimiento o rendimiento.
- R-37 PASS. Dirección editorial declarada antes de maquetar.
- R-38 PASS. Nombre y categoría del encargo, pie provisional explícito.
- R-39 PASS. Español, título, header, main, h1 único, footer y zoom libre. Sin destinos para nav. Chrome confirmó animación desactivada con reduce.
- R-40 PASS. Sin medios ni scripts de terceros. Las fuentes viajan en el build. Sin medición de Core Web Vitals.

## Técnicas visuales

- R-01 PASS. Fondo plano marfil.
- R-04 N/A. Sin iconos.
- R-06 PASS. Nunito local de formas suaves, cuerpo base de 1 rem.
- R-07 PASS. Los dos filetes separan cabecera y pie.
- R-08 N/A. Sin flechas.
- R-09 N/A. Sin insignias.
- R-10 N/A. Sin transparencias de cristal.
- R-12 N/A. Sin sombras.
- R-13 N/A. Sin resplandores.
- R-14 N/A. Sin tarjetas.
- R-19 PASS. Solo el nombre aparece por opacidad durante 200 ms.
- R-22 N/A. Sin ilustraciones.

## Identidad

- PASS. ENERGY 2 / RHYTHM 2 / MOTION 1 en DESIGN.md.
- PASS. Título grande, composición de tres alturas y una entrada breve.
- PASS. El nombre ocupa el centro de la muestra.
- PASS. Márgenes iguales y espacio central flexible.
- PASS. Love concentra el acento tomate.
- PASS. Cursiva compartida por Love y la nota provisional.
- PASS. Dirección de cafetería definida antes del código.

## Calidad, textos y comentarios

- C-1 PASS. Motivos de color, tipo y composición en DESIGN.md.
- C-2 N/A. Ningún control publicado.
- C-3 PASS. Solo identidad, categoría y aviso provisional.
- C-4 PASS. Seis anchos y dos preferencias de movimiento.
- C-5 PASS. El texto comercial procede del encargo.
- R-05 PASS. Una muestra de letra sin secciones de relleno.
- R-11 N/A. Sin elementos redondeados.
- R-15 N/A. Sin llamadas a la acción.
- R-16 PASS. Se revisó el texto visible sin promesas publicitarias.
- R-20 PASS. El remate cursivo distingue Love dentro del nombre unido.
- R-21 PASS. El tema claro conserva el aspecto de carta impresa.
- R-29 PASS. Papel, tinta y un acento.
- R-30 PASS. Composición propia sin copiar otro sitio.
- R-31 PASS. Razones en DESIGN.md y en esta revisión.

La revisión de copy se hizo sobre el texto de App.tsx. El HTML de Vite por sí solo no incluye el contenido renderizado. JSDoc y XML explican la independencia de datos y servicios en una línea por función, sin comentarios decorativos.

## Sprint 2 · Tareas 4 a 6

GATE: DONE (harás la tarea 4 al 6)

gate: build closed at the user's word, after round 1 of 3; 16 FAILs were open at the last run (in .taste-skill/gate.json). Every later stop is allowed.

El alcance termina en T6. El verificador de design-taste-frontend para páginas comerciales completas dio 16 hallazgos y dos advertencias. Ninguna exención. Los criterios funcionales de T4 a T6 se comprobaron aparte.

| Hallazgo | Cantidad | Motivo y seguimiento |
|---|---:|---|
| text-only, cta, moment-none | 3 | La presentación tipográfica todavía no tiene fotos, acción principal ni escena visual. Revisar al integrar la carta y la galería. |
| copy-headline, copy-fact | 2 | La categoría está en la cabecera. El título habla de las franjas. No se añadieron precios, ubicación ni fechas sin confirmar. |
| hero-screen, section-height, one-section | 5 | Inicio comparte la pantalla con el pie. El kit exige secciones de pantalla completa. Revisar ritmo con la demo S6. |
| container-edges, container | 6 | El kit exige .wrap y estructura de su plantilla. React usa .site y el salto de teclado se sitúa fuera del flujo. Comprobar los márgenes al añadir destinos. |

Advertencias de metadatos para compartir y altura de main. copy-lint vio cero palabras en el HTML previo al montaje. La revisión del texto se hizo sobre los componentes y el render. No se midieron Core Web Vitals ni se probó en teléfonos físicos.

### Reproducción

Ejecutar los [controles del frontend](ARQUITECTURA.md) y abrir Inicio. En Chrome se probó el build servido por Vite Preview en 320, 390, 768, 820, 1024 y 1440 px. Tras cada tarea se ejecutaron ESLint, TypeScript y Vite. Ningún error de consola en los recorridos finales. Se usó Playwright local de forma puntual, fuera del repositorio y de CI.

| Orden de Tab | Acción con Enter y clic | Resultado |
|---|---|---|
| 1. Saltar al contenido | Activar al recibir el foco | PASS. Foco en main#contenido. |
| 2. BakedWithLove | Volver a la presentación | PASS. Foco en section#inicio. |
| 3. Volver arriba | Regresar a la cabecera | PASS. Foco en header#cabecera. |

Cada fila se probó desde una carga nueva. Enter se verificó mediante el elemento activo y el clic mediante el fragmento de URL. Un solo destino por identificador. Las capturas de 320 y 1440 px se revisaron visualmente.

### Antislop · Controles aplicables

- R-02 PASS. Sin rayas largas en el texto.
- R-03 PASS. Sin desborde horizontal en seis anchos. Enlaces de al menos 44 px de alto.
- R-17 PASS. No se muestran estimaciones comerciales.
- R-18 N/A. Sin testimonios.
- R-23 PASS. Marca textual y destinos acordados.
- R-24 PASS. Solo Inicio en la navegación principal.
- R-25 PASS. Tinta y acento conservan contrastes de 15,71 y 5,33 a 1 sobre marfil.
- R-26 PASS. Tres enlaces comprobados arriba.
- R-27 N/A. Contenido estático sin peticiones de datos.
- R-28 N/A. Sin preguntas frecuentes.
- R-32 PASS. Foco de 3 px comprobado con Tab y destinos alcanzados con Enter.
- R-33 PASS. Componentes TSX y estilos CSS directos.
- R-34 N/A. Tema claro fijo.
- R-35 PASS. Build y tres recorridos de interacción registrados.
- R-36 PASS. Sin promesas de rendimiento.
- R-37 PASS. Se mantuvo la dirección de DESIGN.md.
- R-38 PASS. El encargo respalda todas las categorías mencionadas.
- R-39 PASS. Idioma español, título, header, nav, main, footer, h1 único y animación desactivada con reduce.
- R-40 PASS. Fuentes locales, sin medios tardíos ni scripts externos.

### Técnicas y composición

- R-01 PASS. Marfil plano.
- R-04 N/A. Sin iconos.
- R-06 PASS. Nunito y título fluido.
- R-07 PASS. Filetes para separar cabecera y pie.
- R-08 N/A. Sin flechas.
- R-09 N/A. Sin insignias.
- R-10 N/A. Sin cristal.
- R-12 N/A. Sin sombras.
- R-13 N/A. Sin resplandores.
- R-14 N/A. Sin tarjetas.
- R-19 PASS. Entrada de 200 ms en el título y respuesta de enlaces.
- R-22 N/A. Sin ilustraciones.

### Identidad de Inicio

- PASS. ENERGY 2 / RHYTHM 2 / MOTION 1 declarados antes de implementar.
- PASS. Entrada única y dos líneas de título.
- PASS. El título concentra la jerarquía.
- PASS. Espacio flexible entre cabecera y pie.
- PASS. Acento tomate para el cierre del título.
- PASS. Cursiva compartida por Love y a la tarde.
- PASS. Dirección de cafetería editorial según DESIGN.md.

### Calidad

- C-1 PASS. Decisiones explicadas en DESIGN.md.
- C-2 PASS. Destinos de los tres enlaces verificados.
- C-3 PASS. Solo presentación, navegación y pie.
- C-4 PASS. Anchos y teclado verificados en Chrome.
- C-5 PASS. Contenido limitado a las franjas confirmadas.
- R-05 PASS. Jerarquía basada en los momentos del día.
- R-11 N/A. Sin superficies redondeadas.
- R-15 PASS. Saltar al contenido y Volver arriba nombran su acción.
- R-16 PASS. Texto descriptivo sin reclamos publicitarios.
- R-20 PASS. Composición de carta con dos líneas y cierre en cursiva.
- R-21 PASS. Fondo de papel claro del sistema visual.
- R-29 PASS. Dos colores base y un acento.
- R-30 PASS. Composición propia en React.
- R-31 PASS. Razones de tipografía, márgenes y visuales documentadas.

Copy y comentarios revisados. Los JSDoc describen límites del contenido, del logotipo y de los documentos legales.

## Sprint 2 · Pruebas permanentes y revisión técnica

### Tarea 7

La [suite de Inicio](../Frontend/tests/inicio.spec.ts) usa @playwright/test 1.66.0 como dependencia de desarrollo. Comprueba foco y geometría en un navegador real. La [configuración](../Frontend/playwright.config.ts) inicia Vite Preview sobre dist en 127.0.0.1:4173 y evita reutilizar un servidor ajeno. Ejecutar el build antes de la suite. El trabajo Frontend de [CI](../.github/workflows/ci.yml) instala Chromium y sus dependencias de Linux y ejecuta las pruebas tras compilar. actionlint 1.7.12 devolvió 0.

Los 12 casos iniciales pasaron. Un control temporal exigió que existiera un ancla inexistente y Playwright devolvió 1, como se esperaba. Se retiró ese caso antes de la ejecución definitiva. Esto demuestra la propagación local del fallo. El bloqueo de un PR sigue sin verificar.

### Tarea 8

Se separaron las pruebas de teclado por enlace para aislar fallos sin recargar la página con parámetros artificiales. La prueba del pie permite desplazamiento vertical. Se añadió movimiento reducido al recorrido permanente. SiteHeader, Introduction y SiteFooter ya tienen responsabilidades separadas y carecen de estado compartido. La revisión no justificó nuevas abstracciones ni cambios en el diseño.

| Verificación | Evidencia |
|---|---|
| ESLint, TypeScript y Vite | Correctos antes y después de ajustar las pruebas. Incluyen la configuración y los casos TS. |
| Chromium | 24 de 24. Seis casos en cada ancho de 320, 390, 768 y 1440 px. Comprueban ancho, tres recorridos de teclado, movimiento reducido y clics. |
| Zoom de escritorio | Chrome con perfil temporal al 200 %, ventana de 1440 × 900 y área de 712 × 402 píxeles CSS. Documento de 712 px sin desborde horizontal. El pie requiere desplazamiento vertical. Los tres destinos recibieron el foco. |
| Contraste | Colores calculados en el navegador sobre marfil. Tinta 15,71 a 1, texto de acento 5,33 a 1 y salto al contenido 15,71 a 1. |
| Movimiento | Con preferencia normal se observó reveal y transición de 200 ms. Con reduce se observó none y 0 s. |

La primera captura reescalada al 200 % recortó la vista. Se verificó el ancho del documento, la posición de los bloques y la captura nativa de Chrome. Node indicó que FORCE_COLOR prevalece sobre NO_COLOR en la terminal. El aviso solo afecta al formato del registro.

No se han probado dispositivos físicos, otros motores ni la ejecución remota en Ubuntu. Los hallazgos del verificador comercial de T4 a T6 siguen documentados para la demo. El usuario hará el PR al iniciar S3.

## Sprint 3 · Tareas 1 y 2

Comprobación puntual de los módulos TypeScript servidos por Vite en Chromium mediante Playwright. Se emularon America/Bogota, America/Los_Angeles, Asia/Tokyo y Europe/Madrid. La suite permanente de reglas con Vitest corresponde a T8.

| Prueba | Resultado |
|---|---|
| T1. Seis instantes en cuatro zonas | 24 comprobaciones correctas. Incluyen medianoche de domingo a lunes, cambio de año, apertura de domingo y corte de mediodía. |
| T2. Semana completa del 13 al 19 de diciembre de 2026 | Los siete horarios coinciden con la tabla comercial en las cuatro zonas. |
| T2. Cinco excepciones simuladas | Lunes abierto, almuerzo extendido, cambio simultáneo de jornada y cortes, cierre a las 14:00 y cierre total. Todas pasaron en las cuatro zonas. |
| T2. Vigencia | Al pasar la medianoche colombiana entra la apertura excepcional del lunes y el martes vuelve al horario habitual. Sin excepciones se conserva el viernes normal. |
| T2. Seis configuraciones inválidas por zona | Se rechazaron horas fuera de rango, jornada invertida, apertura o cierre incompletos y cortes iguales o invertidos. |
| Regresión | ESLint, TypeScript y Vite correctos. Las 24 pruebas permanentes de Inicio pasaron. Son independientes de las pruebas del reloj. |

Para una comprobación manual, iniciar Vite con npm.cmd run dev desde Frontend y ejecutar en la consola del navegador de desarrollo. Las fechas siguientes son datos de prueba.

```js
const { getRestaurantTime } = await import('/src/services/restaurant-time.ts')
const { getBusinessHours } = await import('/src/services/business-hours.ts')
const monday = new Date('2026-12-14T05:00:00Z')
const special = { '2026-12-14': { opens: '09:00', closes: '14:00' } }
console.log(getRestaurantTime(monday))
console.log(getBusinessHours(monday))
console.log(getBusinessHours(monday, special))
console.log(getBusinessHours(new Date('2026-12-15T05:00:00Z'), special))
```

Se espera el lunes 14 a las 00:00 de Colombia, null sin excepción, jornada excepcional de 09:00 a 14:00 y jornada habitual del martes de 08:00 a 19:00. Las consultas devuelven la configuración del día completo.

## Sprint 3 · Tareas 3 y 4

Pruebas puntuales con módulos cargados mediante Vite. La integración permanente de las reglas en Vitest sigue asignada a T8.

| Control | Resultado |
|---|---|
| Franja activa | 20.160 minutos verificados. Siete días habituales y siete escenarios de excepción, con 1.440 minutos por jornada colombiana. |
| Excepciones simuladas | Lunes abierto, cierre total, cierre a las 14:00, almuerzo ampliado, apertura a las 15:00, cierre a las 11:30 y cambio de inicio del almuerzo. |
| Reloj controlado de Chromium en Tokio | De 11:29:59 a 11:30 de Colombia pasó de mañana a mediodía. Al simular una pestaña oculta durante cuatro horas y volver, notificó tarde. Tras cancelar la suscripción no hubo más avisos. |
| Datos | Cinco categorías y 13 identificadores distintos. Comparación exacta de nombres y franjas contra la tabla de Daniel. Mañana 12, mediodía 9, tarde 13, vista completa 13. |
| Estados simulados | Un agotado publicado aparece en las tres franjas y la vista completa. Conserva su estado tras reasignarlo. Un borrador y un retirado permanecen ocultos. Una consulta vacía devuelve una lista vacía. |
| Regresión | ESLint, TypeScript y Vite correctos. Pasaron las 24 pruebas existentes de Inicio. |

Con Vite en desarrollo se pueden reproducir los cortes del martes y la distribución en la consola del navegador.

```js
const { getActiveSlot } = await import('/src/services/menu-schedule.ts')
const { sharedProducts } = await import('/src/data/shared-products.ts')
const { productsForSlot } = await import('/src/services/menu-products.ts')
for (const time of ['07:59', '08:00', '11:30', '15:00', '19:00']) {
  const slot = getActiveSlot(new Date('2026-12-15T' + time + ':00-05:00'))
  console.log(time, slot, productsForSlot(sharedProducts, slot).length)
}
```

Se esperan los recuentos 13, 12, 9, 13 y 13. Antes de abrir y al cerrar, null permite consultar la selección completa. No hay datos de inventario real ni persistencia en esta etapa.

## Sprint 3 · Tareas 5 a 7

Se utilizó la versión compilada de Vite, con el navegador en zona de Tokio y el reloj de prueba fijado a instantes conocidos en Colombia. ESLint y TypeScript pasaron. La suite permanente de Inicio pasó 28 de 28 casos tras incorporar Nuestra carta al orden de enlaces. Los siguientes ensayos adicionales son puntuales. Queda llevar los escenarios del selector a CI en T8.

| Prueba | Resultado |
|---|---|
| Selección abierta | A las 09:00 del martes en Colombia se seleccionó Mañana con seguimiento activo. |
| Selección cerrada | El lunes se mostró el aviso con Toda la carta seleccionada. |
| Clics | En cada ancho se recorrieron Toda la carta, Mañana, Mediodía y Tarde. Los recuentos fueron 13, 12, 9 y 13 sin duplicados. El croissant quedó fuera de Mediodía y el frappé fuera de Mañana. |
| Teclado | Flecha izquierda cambió de Tarde a Mediodía. El radio enfocado mostró un contorno de 3 px. La casilla devolvió la selección a Mañana. |
| Reloj y tacto | En una pantalla táctil emulada se eligió Tarde a las 11:29:55. La hora cruzó las 11:30 y se conservó Tarde mientras el estado indicó Mediodía. Al tocar Seguir horario volvió Mediodía. Luego cambió a Tarde y finalmente a Toda la carta al cerrar. |
| Distribución | Una columna a 320 y 390 px, dos a 768 px, tres a 1024 y 1440 px. Sin desborde horizontal. El selector varió menos de un píxel vertical al cambiar de filtro. |
| Tarjeta aislada | Datos sintéticos en memoria. Agotado y el precio de prueba se mostraron. El contenedor conservó 320 × 240 px antes y después de cargar una imagen de ensayo y ante una imagen inválida. El error mostró Foto no disponible. |

Durante la comprobación inicial de clics, el texto interceptó el puntero al aplicarse la transformación de pulsación. Se corrigió con pointer-events en la etiqueta visual. Se verificó el clic nativo en cada opción. La primera prueba aislada usó una importación incorrecta del módulo React DOM en el navegador de desarrollo. Se corrigió el ensayo y se repitió correctamente.

### Revisión antislop de la carta

- R-02, R-16, R-17, R-18, R-36 y R-38 PASS. El título y los nombres proceden de la referencia y de Daniel. Los contadores se calculan sobre la selección. La maqueta avisa de los datos pendientes y se omiten testimonios, precios ficticios y etiquetas de stock inventadas.
- R-03, R-25 y R-32 PASS. Cinco anchos sin desborde, tinta y acento del sistema sobre marfil, foco de teclado de 3 px y etiquetas táctiles de al menos 44 px.
- R-23, R-24 y R-26 PASS. Icono de imagen pendiente según las capturas. La marca llega a #inicio, Nuestra carta a #carta, el salto a #contenido y Volver arriba a #cabecera. Los cuatro radios y la casilla tienen efectos comprobados.
- R-27 PASS por inspección del estado vacío y prueba de la imagen fallida. La carta local no necesita red. No se ensayó una API comercial.
- R-33 y R-37 PASS. Componentes y estilos locales de acuerdo con las tres capturas, sin dependencias nuevas.
- R-39 y R-40 PASS. Grupo de radios nativo, texto de servicio con role=status, movimiento reducido en CSS y dimensiones 4:3. No se midió el CLS de campo.
- R-04, R-06, R-09, R-14, R-19 y R-31 PASS. El marcador señala fotos pendientes, la etiqueta comunica disponibilidad, la cuadrícula permite comparar productos y las transiciones duran 200 ms. Motivos y composición en DESIGN.md.
- C-1 a C-5 PASS para la muestra local. Las limitaciones de datos y pruebas físicas se mantienen. R-28 y R-34 no aplican. No hay preguntas frecuentes ni cambio de tema.

No se probó en dispositivos físicos. El análisis de texto sobre index.html sin montaje devolvió cero palabras. La revisión se hizo con el contenido renderizado.

### Verificador de diseño de la carta

design-taste-frontend devolvió `GATE: FAIL 28 (round 2 of 3)`, con cuatro advertencias y cero exenciones. Este resultado es independiente de las pruebas funcionales de Playwright.

La primera ronda detectó un problema de foco. El radio nativo ahora dibuja el fondo y el contorno de foco. En la segunda ronda, overlap-text señaló el radio y su propio texto Mediodía a 390 y 1440 px. La etiqueta se superpone al fondo del control por diseño. Se comprobó su legibilidad en la captura móvil y la selección con ratón y teclado.

Los otros 27 hallazgos corresponden a imágenes, llamadas a la acción, textos, animación, altura y espaciado de secciones, contenedores y líneas divisorias. Se conservaron los marcadores sin fotografías, el título y las divisiones de la referencia. Queda pendiente revisar la composición con contenido definitivo. No se ejecutó una tercera ronda.

## Sprint 6 · Cierre local del 13 de diciembre de 2026

Pasaron lint, 38 pruebas unitarias, compilación de producción y 120 ejecuciones de Chromium con tres trabajadores. En .NET pasaron la compilación Release sin restaurar paquetes y la comprobación HTTP del puerto 5087. El [ensayo](DEMO-VISUAL.md) forma parte de las 120 ejecuciones. Consultar [resultados y pendientes](SPRINT-06.md) para distinguir pruebas locales, CI remota y aceptación del cliente.

La ejecución posterior del PR falló en tres pruebas de Galería. [INC-S6-001](INC-S6-001.md) recoge la reproducción, la corrección tipográfica, las validaciones locales y el criterio de cierre en Ubuntu.
