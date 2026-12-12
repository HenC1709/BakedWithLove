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
