# Sprint 6 · Demostración visual

Cierre del 13 de diciembre de 2026. Ocho tareas del [roadmap](ROADMAP.md) completadas. Daniel Martínez revisó las ocho páginas del PDF y dio conformidad al diseño y autorización comercial para S7. La aceptación final del software y la publicación comercial quedan pendientes. Ver [inventario y prioridades](SPRINT-07.md).

| Tarea | Objetivo, alcance y dependencias | Criterios |
|---|---|---|
| 1 | Auditar la rama de demo a partir del cierre de S5. Revisar módulos, dependencias, CI y rendimiento local. | Inventario y riesgos trazables, pruebas de referencia, tamaño del build y mediciones reproducibles. |
| 2 | Cubrir con Vitest las funciones puras de S3 y con Playwright la elección manual ante un cambio del reloj. Depende de T1. | Verificar límites en hora de Colombia, fin de año, horarios inválidos, precedencia y vuelta al horario habitual, catálogo público y selección manual. Ejecutar ambas suites y añadir el control unitario a CI. |

## T1 · Línea base verificada

Punto de partida aa0973f en feature/sprint-06-visual-demo, sin cambios locales. Windows, Node 26.13.1, npm 11.20.0 y SDK .NET 10.0.404. Inspección de src, Backend, dependencias, pruebas y .github/workflows/ci.yml.

- Frontend/src tiene 16 TSX (14 archivos de componentes más App y main), 15 TS y 11 CSS. Los estilos más largos son base.css (181 líneas) y menu.css (166). No se justificó dividirlos solo por tamaño. El componente Photo comparte carga, ausencia y error entre carta, galería e historia.
- React y React DOM 19.3.1 y Nunito 5.3.1 son las tres dependencias directas de producción. Vite 8.4.2, TypeScript 6.0.3, ESLint 10.17.0 y Playwright 1.66.0 son herramientas de desarrollo. npm ls --depth=0 no señaló paquetes faltantes. La inspección no equivale a una auditoría de vulnerabilidades.
- El selector combina el reloj de menu-schedule con una decisión local de MenuSection. El horario semanal se comparte con Contacto. MenuGroups muestra muestras locales, mientras getPublishedProducts representa la consulta comercial. No hay conexión comercial ni editor. Backend contiene el proyecto net10.0 y Program.cs con GET /api/health.
- El roadmap anunciaba Vitest desde S3, pero faltaban paquete, pruebas y paso de CI. La prueba de navegación suma paradas de Tab de distintos componentes, lo que exige mantenimiento cuando cambian los controles. Ver [deuda y prioridades](DEUDA-TECNICA.md).

### Reproducción y resultados antes de introducir Vitest

Desde Frontend, npm.cmd run lint, npm.cmd run build y npm.cmd run test:e2e -- --workers=3 --reporter=dot. Pasaron ESLint, TypeScript, Vite y 72 de 72 ejecuciones en Chromium. JS 243,46 kB (77,01 kB gzip) y CSS 13,44 kB (3,61 kB gzip). Desde la raíz, dotnet build Backend -c Release --no-restore y ./scripts/Test-ApiHealth.ps1 -Port 5087 con dependencias ya restauradas. Cero advertencias y errores en .NET y HTTP 200 con status ok.

Se abrió / en Vite Preview sobre 127.0.0.1:5185, en contextos nuevos de Chromium, altura 900 px, densidad 1, sin limitación de red o CPU. Se instalaron observadores de largest-contentful-paint y layout-shift antes de navegar. Tras networkidle se esperaron 1100 ms sin interactuar. Una muestra por ancho. Se sumaron los desplazamientos sin entrada reciente durante esta ventana breve.

| Ancho | LCP local | Desplazamiento acumulado | Recursos sin documento |
|---|---:|---:|---:|
| 390 px | 288 ms | 0,000911 | 6 |
| 1440 px | 320 ms | 0,020197 | 6 |

Son referencias de laboratorio, sin extrapolación a campo ni puntuación Lighthouse. Las mediciones ampliadas corresponden a T5. La consulta de caché npm requirió acceso fuera del entorno aislado. Una lectura inicial de PowerShell usó una ruta inválida y se repitió con el patrón *.ts.

## T2 · Dominio comercial verificado

Se incorporó Vitest 5.1.2 como dependencia de desarrollo, compatible según el registro npm con Node 26 y Vite 8. Las funciones puras se ejecutan en Node sin cargar React, simular el DOM ni instalar otro navegador. El script test:unit limita la búsqueda a tests/unit. Playwright recoge únicamente archivos .spec.ts. No cambió el código público ni el peso de la compilación.

| Pruebas permanentes | Cobertura |
|---|---|
| [Horario](../Frontend/tests/unit/horarios.test.ts) | Lunes cerrado, cortes del martes, viernes 19:59 en Tarde y 20:00 cerrado, sábado extendido y domingo 08:59 cerrado, 09:00 abierto y 18:00 cerrado. A las 04:59:59 UTC del 1 de enero de 2027 en Bogotá todavía es 31 de diciembre. A las 05:00 UTC cambian fecha, día y excepción. |
| [Catálogo](../Frontend/tests/unit/productos.test.ts) | Disponibilidad compartida, borradores y retirados invisibles en todas las consultas, franja vacía y 13 fichas únicas con 34 asociaciones. El filtrado presupone una ficha de entrada por identificador. |
| [Selector](../Frontend/tests/horario.spec.ts) | Con visitante en Tokio, se adelanta el reloj de Playwright cinco segundos en cada límite. Al llegar a las 11:30 de Colombia se conserva Tarde. Al cerrar el viernes se conserva Mañana. Seguir horario recupera Mediodía o Toda la carta respectivamente. Un módulo de prueba aislado permite ensayar una franja sin resultados. |

### Precedencia y errores de excepciones

Los ejemplos son sintéticos. No se cargó ningún festivo real. [getBusinessHours](../Frontend/src/services/business-hours.ts) evalúa solo la fecha local consultada.

| Entrada | Resultado actual |
|---|---|
| Sin clave para la fecha | Se utiliza el horario semanal. Al día siguiente de una excepción se vuelve al horario de ese día salvo que exista otra excepción. |
| Valor null | Cierre total, aunque corresponda abrir. Las franjas no reabren el local. |
| Apertura y cierre juntos | Reemplazan la jornada completa, incluso en lunes. Los cortes omitidos conservan sus valores habituales. |
| Solo uno o ambos cortes | En día abierto se heredan las horas de apertura y cierre. En lunes sin jornada explícita se lanza RangeError. |
| Cierre temprano o coincidente con el cambio de franja | La jornada limita el servicio. Por ejemplo, a las 14:00 de un día que cierra a esa hora no hay servicio, aunque el corte de tarde sea a las 15:00. |
| Solo apertura o solo cierre, formato distinto de HH:mm, hora inexistente, límites iguales o invertidos | RangeError al consultar esa fecha. También se valida el orden de los cortes tras combinar los valores normales y excepcionales. No se admiten jornadas que crucen medianoche. No se aplica una corrección silenciosa. |
| Fecha repetida con cierre y apertura contradictorios | El mapa solo admite un valor por fecha. En Node se comprobó que Object.fromEntries conserva la última entrada en ambos órdenes. El cálculo ya no recibe la contradicción. Esto no establece una prioridad comercial. |
| Clave mal formada o fecha inexistente | No coincide con una fecha local válida y no se aplica. No hay validación global del calendario en la maqueta. |

Para S6 T6 se recomienda exigir al futuro editor y a la API que rechacen fechas inválidas y duplicadas antes de convertirlas en mapa. Validar el conjunto antes de publicar para conservar la última versión válida. Hoy un RangeError al consultar una regla inválida no ofrece esa recuperación. No se implementó persistencia ni resolución de conflictos en T2.

### Resultados finales

Desde Frontend pasaron npm.cmd run lint, npm.cmd run test:unit (38 pruebas), npm.cmd run build y npm.cmd run test:e2e -- --workers=3 --reporter=dot (84 ejecuciones en Chromium). Las 38 unitarias también pasaron con TZ=UTC y TZ=Pacific/Auckland. El aviso de consola NO_COLOR y FORCE_COLOR no afectó a los resultados. Las pruebas de navegador se ejecutaron en 320, 390, 768 y 1440 px. El [workflow](../.github/workflows/ci.yml) añade el paso unitario antes de compilar. Queda pendiente observar la ejecución remota en un PR.

## T3 · Galería e interacción

Objetivo cumplido. Convertir los ensayos de S4 en pruebas permanentes sobre la galería existente, después de estabilizar el reloj en T2. [Galería en Playwright](../Frontend/tests/galeria.spec.ts) cubre cuatro escenarios a 320, 390, 768 y 1440 px. Las 16 ejecuciones pasaron.

- Filtros visibles, exclusión de categorías vacías, contador, orden y foto destacada al volver a Todas.
- Diálogo, recorrido circular, flechas, desplazamiento dentro del zoom, restablecimiento al cambiar la foto, Escape y foco en el disparador.
- Toque emulado, visor con una sola foto y conservación del filtro tras cerrar.
- Descarga retenida, movimiento reducido, dimensiones estables y error de miniatura y ampliación. La primera compilación del ensayo rechazó offsetWidth sobre un posible SVG. Se corrigió la medición con clientWidth y clientHeight.

## T4 · Revisión visual y de accesibilidad

Objetivo cumplido en Chromium local. Tras T3 se revisó la composición de los cinco destinos, los documentos y el visor. Criterios de salida: sin desbordamiento horizontal en las anchuras acordadas, recorrido de teclado funcional, movimiento reducido y hallazgos documentados. Se mantuvieron las referencias aprobadas y los tokens de diseño.

Se comprobaron 320, 390, 430, 768, 1024, 1366, 1440 y 1920 px. La carta y la galería tienen una columna en los tres primeros, dos a 768 y respectivamente tres y dos a partir de 1024. Se repitió la comprobación duplicando el tamaño raíz del texto. Es una simulación de ampliación tipográfica, no una prueba en dispositivos físicos.

- A 320 px y texto al 200 %, el contenido medía 332 px. El visor ocupaba 471 px internos y el selector cortaba palabras. Se limitó la cuadrícula, se apilaron los años y las fotos cuando falta espacio y se permitió redistribuir botones y franjas. La página y el visor miden ahora 320 px. [Inicio](../Frontend/tests/inicio.spec.ts) incluye la regresión de ampliación en los cuatro perfiles de CI.
- axe-core 4.14.1 detectó que el nombre del zoom omitía el texto 2×. También señaló para revisión la etiqueta del precio en strong. Se incluyó 2× en el nombre y se añadió texto para lectores de pantalla con el importe en pesos colombianos.
- Segunda pasada de axe-core sin infracciones detectadas en la página completa a 320 y 1440, el visor de escritorio y los tres documentos a 320. Quedó una regla manual en la página. Se comprobó que cada botón de ampliación contiene el título visible correspondiente en su nombre accesible. No se probó lector de pantalla real. Navegación y galería pasaron 60 ejecuciones tras los ajustes.

### Revisión de las 28 observaciones históricas de S4

El verificador de diseño agotó las rondas en S4. Esta clasificación de su informe local no equivale a una nueva aprobación automática.

| Observaciones | Decisión |
|---|---|
| overlap-text (1) | El radio cubre el área de su etiqueta a propósito. Se conservan el control nativo, el texto superpuesto y el foco. Se corrigió el reflujo con texto grande. |
| hero-fill, no-visual, cta (2), moment-none (5 en total) | Mantener la entrada tipográfica y la carta a continuación. No hay pedidos ni reservas que justifiquen llamadas comerciales. Respetar movimiento reducido. |
| copy-headline, copy-fact, copy-headings (3) | Conservar la cabecera y los títulos aprobados sin inventar reclamos comerciales. |
| hero-screen (2), section-height (3), section-air (2), one-section (2) | Conservar alturas de contenido y secciones de longitud variable. La página ya incorpora historia, contacto y enlaces legales. |
| container-edges (6), container (1), off-grid (1), row-lines (2) | Mantener el contenedor propio, las cabeceras centradas y el enlace de salto visible al enfocar. Una última fila parcial conserva el ancho de las fichas. No añadir productos de relleno. |

## T5 · Rendimiento, privacidad y mantenimiento

Objetivo cumplido en laboratorio tras T4. Límites de rendimiento, accesibilidad y buenas prácticas de 90, 95 y 95 puntos, LCP de hasta 2,5 s y CLS de hasta 0,1. Se midió Inicio con Lighthouse 13.8.0 programático sobre Vite Preview, perfiles móvil predeterminado y escritorio, Chromium sin interfaz y caché de navegación reiniciada. Lighthouse y axe-core se instalaron en una carpeta temporal. No son dependencias del sitio.

| Perfil final | Rendimiento | Accesibilidad | Buenas prácticas | LCP | CLS | Bloqueo total |
|---|---:|---:|---:|---:|---:|---:|
| Móvil | 100 | 100 | 100 | 757 ms | 0,00109 | 7 ms |
| Escritorio | 100 | 100 | 100 | 460 ms | 0,02397 | 0 ms |

Las mediciones previas a la refactorización daban los mismos puntos, con LCP de 755 y 455 ms. No se atribuye una mejora de velocidad a diferencias tan pequeñas. El JS final pesa 243 562 bytes y el CSS 13 907. Lighthouse señala la cadena de recursos, el CSS inicial en móvil y JavaScript no utilizado en la primera vista de escritorio. Con los objetivos cumplidos no se fragmentó la aplicación. Las cifras son de una ejecución por perfil, no datos de campo.

[Estabilidad](../Frontend/tests/estabilidad.spec.ts) retiene las imágenes, comprueba el esqueleto visible y evalúa el CLS de la navegación hasta que la primera foto del destino se presenta. Excluye desplazamientos tras interacción y aplica ventanas de hasta cinco segundos. La comprobación automática falla por encima de 0,1. Estos valores incluyen el montaje inicial, no solo el cambio de imagen.

| Destino | 320 px | 390 px | 768 px | 1440 px |
|---|---:|---:|---:|---:|
| Carta | 0 | 0,000159 | 0,021820 | 0,018149 |
| Galería | 0,000067 | 0,003817 | 0,016042 | 0,000162 |

El recorrido de los cinco destinos, detalle de producto y ampliación registró diez rutas únicas del mismo origen. Cero terceros, WebSockets, cookies y escrituras persistentes observadas al final. [Privacidad](../Frontend/tests/privacidad.spec.ts) intercepta una petición local de ensayo. Los recuentos acumulados antes de responder, tras rechazar, aceptar y retirar fueron 0, 0, 1 y 1. No se incorporaron servicios de seguimiento.

Para DT-07 se sustituyó el recuento de controles ajenos al pie por Shift+Tab desde el inicio. El cálculo de franja ahora convierte el instante a hora colombiana una sola vez y conserva la consulta por fecha existente. Sin cambios de reglas comerciales.

### Cierre parcial de T5

Pasaron npm.cmd run lint, npm.cmd run test:unit (38), npm.cmd run build y npm.cmd run test:e2e -- --workers=3 --reporter=dot (116). Las ocho comprobaciones de CLS se repitieron para extraer las anotaciones JSON. Informes locales ignorados por Git en .taste-skill/s6-mobile-final.html, s6-desktop-final.html y s6-cls.json. CI remota no ejecutada.

## T6 · Planificación de la Minimal API

Objetivo cumplido en documentación. Partimos de las reglas cubiertas en T2, la revisión de T5 y las operaciones acordadas con Daniel. La implementación y las pruebas operativas quedan para S7–S11. El único endpoint actual sigue siendo GET /api/health.

| Criterio de aceptación | Resultado |
|---|---|
| Responsabilidades y transición | [Arquitectura](ARQUITECTURA.md). C# decide qué está publicado, el servicio vigente y las existencias. React mantiene presentación, filtro manual y estados de red. |
| Persistencia y recuperación | [Modelo](MODELO-DATOS.md). EF Core 10 y SQLite aprobados para una instancia. Relaciones, transacciones, excepciones, archivos, restauración y revisión de alternativas. |
| Contratos públicos y privados | [Contratos REST](API-CONTRACTS.md). Ejemplos sintéticos, roles, sesión, errores, previsualización, publicación y lotes con control de versión. |
| Cobertura futura | Matriz de pruebas desde S7 en arquitectura. Separar pruebas de reglas, integración con base real y recorridos de dos dispositivos. |

En la primera revisión de T6 se verificaron 69 enlaces locales, tres ejemplos JSON, la correspondencia de revisión y producto entre ejemplos y la ausencia de entradas repetidas en las tablas de operaciones. git diff --check pasó con avisos de finales de línea. No se recompiló ni se ejecutaron pruebas HTTP porque solo cambió la documentación.

En S7 revisar los requisitos de disco persistente, los límites de fotos y el presupuesto del editor institucional. Definir el intervalo de actualización de disponibilidad antes de S9. No hay nuevas tablas, migraciones ni dependencias.

### Revisión de arquitectura aprobada

Cada decisión incluye sprint de implementación y pruebas de aceptación futuras. Los plazos de retención y los límites de procesamiento son propuestas para validar con el alojamiento y el presupuesto.

| Documento | Decisiones |
|---|---|
| [Modelo de datos](MODELO-DATOS.md) | ARQ-01 disponibilidad en borrador, ARQ-03 lectura consistente y ARQ-06 retención. |
| [Contratos](API-CONTRACTS.md) | ARQ-02 revocación de sesiones, ARQ-07 vida y dependencias, ARQ-08 procesamiento de fotos. |
| [Arquitectura](ARQUITECTURA.md) | ARQ-04 custodia de claves y ARQ-05 recuperación administrativa. |

## T7 · Ensayo de la demo

Con la compilación de T5 y los límites de T6, recorrer los cinco destinos y los tres borradores legales. El [guion](DEMO-VISUAL.md) identifica los datos pendientes y permite repetir el ensayo. Pasaron cuatro recorridos de Chromium con reloj controlado y seis capturas por ancho. Se verificó la selección manual al mediodía, el cierre, la navegación y la ausencia de peticiones externas y cookies durante el recorrido.

## T8 · Cierre local

Tras T7, reproducir las comprobaciones locales, contrastarlas con el [flujo de CI](../.github/workflows/ci.yml) y asignar los pendientes. Pasaron ESLint, 38 pruebas Vitest, TypeScript, Vite y 120 pruebas Playwright, incluidas las cuatro de T7. Compilación Release de .NET sin errores ni advertencias y GET /api/health con HTTP 200 y status ok. Se reutilizaron dependencias instaladas. Node avisó de la prioridad de FORCE_COLOR sobre NO_COLOR.

El [PR 5](https://github.com/HenC1709/BakedWithLove/pull/5) se integró tras corregir [INC-S6-001](INC-S6-001.md). La CI de 7916858 pasó con 41 pruebas unitarias y 120 de Chromium. Sigue pendiente comprobar el bloqueo de integración ante fallos. Ver [deuda técnica](DEUDA-TECNICA.md).

- S7 autorizado. Confirmar datos, almacenamiento, acceso y recuperación con el titular.
- S8 debe probar publicación atómica, concurrencia y retención con SQLite.
- S9 debe resolver la actualización de existencias y las sesiones revocadas en el editor.
- S10 debe validar el coste de la edición institucional antes de implementarla y comprobar las cargas de fotos.
- S11 debe ensayar restauración, recuperación de acceso y fallos de dependencias antes del acceso de S12.
