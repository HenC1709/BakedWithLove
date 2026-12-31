# Sprint 9 · Carta pública y editor privado

Rama `feature/sprint-09-menu-integration`. Inicio en `3fda736` tras integrar el PR #8. [Regresión heredada de S8](SPRINT-08.md#L835) de 948/948 en Windows, con 787 xUnit, 41 Vitest y 120 Playwright. Se mantiene el [orden original](ROADMAP.md#L123) y el [criterio de aceptación entre dispositivos](GESTION-CARTA.md#L76).

## Decisiones ratificadas por el Tech Lead

- D01. Desde T01-B, `GET /api/menu` es la única fuente comercial de la carta pública. Ante un fallo no se recurre a datos de demostración.
- D02. T02 actualizará la carta cada 60 segundos mientras esté visible, sin consultas superpuestas y conservando la selección manual. Se mantienen las [reglas de visibilidad y cambio de servicio](ARQUITECTURA.md#L249).
- D03. T04 guardará las fichas secuencialmente, identificará los resultados parciales y conservará los cambios pendientes.
- D04. T03 definirá la entrada administrativa diferenciada de la navegación pública.
- D05. Se conservará la identidad visual aprobada en S6. El editor administrativo tendrá una evaluación específica antes de construirlo.
- D11. La entrada privada será `/admin`, separada de la navegación pública. Su integración corresponde a T03-B.
- D12. Cuando no pueda comprobarse la sesión, ocultar el contenido privado y ofrecer una comprobación explícita.
- D13. Si el cierre es incierto, mantener el bloqueo hasta consultar la sesión. Si sigue vigente, conservar la intención de cierre y permitir únicamente otro cierre explícito, sin volver a abrir el panel.
- D14. Comprobar la sesión al entrar, al recuperar visibilidad y al restaurar la página desde el historial. Sin sondeo periódico ni sincronización entre pestañas.

## S9-T01-A · Tipado, lectura y adaptación

El Tech Lead aprobó la subdivisión de T01 y la implementación técnica local de T01-A.

### Archivos y alcance

- [Modelo público](../Frontend/src/models/public-menu.ts). Se reutilizan los campos comerciales y las franjas del producto. Se excluye la fase editorial y se representa la foto completa o null. El [DTO efectivo](../Backend/Features/Catalog/PublicMenuDto.cs) distingue valores ausentes, falsos y nulos.
- [Validación](../Frontend/src/services/validate-public-menu.ts). El JSON entra como unknown. Se comprueban estructura, identificadores, categorías representadas, fichas únicas, asignaciones, disponibilidad, referencias de foto, semana y jornada, horas y sellos UTC. Se rechazan enteros que JavaScript no pueda representar con seguridad. No se reconstruye el calendario ni se calcula la franja.
- [Lectura y adaptación](../Frontend/src/services/public-menu.ts). GET relativo a /api/menu sin credenciales, con AbortSignal opcional. Se exige 200 y JSON compatible. Los errores HTTP conservan el estado en el mensaje y se propagan los fallos de transporte, cancelación y análisis. Sin reintentos ni muestras. Se retienen revisionId, sequence y asOf. La agrupación sigue las categorías recibidas y conserva el orden editorial dentro de cada grupo. Por defecto se usa service.activeSlot. null selecciona toda la carta. La ficha conserva la referencia fotográfica completa y el adaptador de tarjeta ofrece la miniatura si existe.
- [Vite](../Frontend/vite.config.ts). Se añadió GET /api/menu a la lista permitida del proxy HTTPS local, con consulta opcional. Se mantienen la verificación TLS y el proxy HTTP existente. Sin nuevas rutas administrativas.
- [Pruebas](../Frontend/tests/unit/public-menu.test.ts) y este registro completan los seis archivos de T01-A.

### Evidencia local

**187/187 pruebas frontend satisfactorias.** Pasaron 67 pruebas Vitest, incluidas 26 nuevas, y 120 de Playwright Chromium. Se acreditó la integración local por HTTP y HTTPS. Las 787 pruebas xUnit de S8 se mantienen como evidencia heredada y quedan fuera del total ejecutado en T01-A.

| Comprobación | Resultado |
|---|---|
| Vitest completo | 67/67. Las 41 anteriores y 26 nuevas. Se verifican instantánea, orden entre categorías y dentro de ellas, pertenencia múltiple, agotado, precio cero, foto, opcionales, cierre, vacío, HTTP, transporte, cancelación y rechazo de datos incompatibles. |
| ESLint y compilación | npm run lint sin advertencias. npm run build completó tsc --noEmit y Vite. |
| Playwright Chromium | 120/120 sobre la interfaz existente. La primera ejecución aislada no encontró el navegador. Tras liberar los puertos ocupados por sus servidores Vite se repitió con Chromium local. |
| Integración HTTP y HTTPS | El lector cargado desde Vite en Node, resolviendo la ruta relativa contra el origen local, obtuvo la revisión sintética con sequence 7, dos fichas y una agotada. GET con slot=morning devolvió una ficha. El proxy TLS devolvió 404 para /api/admin/draft, /api/ready, /api/menu/other y POST /api/menu. |
| Repositorio | git diff --check correcto. Sin escrituras en Git. dev.ps1 preexistente y stash 78ceefb preservados. |

Se usó [PublicMenuHost](../Backend.Tests/Catalog/PublicMenuHost.cs) de la compilación Release de S8 mediante un ejecutable temporal, con Kestrel, SQLite físico temporal y datos sintéticos. Vite HTTP 5173 hacia 5080 y HTTPS 5443 hacia 5444. El primer intento TLS en aislamiento terminó con 502 al interrumpirse la conexión. Ambas rutas funcionaron fuera del aislamiento con certificado efímero y confianza limitada al proceso, sin modificar la confianza del sistema.

### Límites y continuidad

- La validación de forma deja las reglas comerciales al servidor. El servidor representa `sequence` como `Int64`. Si supera `Number.MAX_SAFE_INTEGER`, el lector rechaza la respuesta para evitar ordenar instantáneas con pérdida de precisión.
- Al cierre de T01-A, la interfaz aún usaba menuPreview. La integración visual y la protección del estado React frente a respuestas superadas se verificaron en T01-B.
- No se ejecutó una regresión integral del backend, CI remota ni validación de producción. Se mantienen los [riesgos y límites de S8](SPRINT-08.md#L829), incluido SEG-30 abierto globalmente.

## S9-T01-B · Integración visual de la carta pública

T01-A cerrada por el Tech Lead en `329b23140be7aa97ce05ffc7145318fc266e9cba`. Rama `feature/sprint-09-menu-integration`. Referencia frontend de 187/187 (67 Vitest y 120 Playwright). El Tech Lead aprobó técnicamente T01-B en local.

### Flujo y archivos afectados

- [MenuSection](../Frontend/src/components/menu/MenuSection.tsx) conserva la instantánea aceptada y la selección manual. [TimeSlotSelector](../Frontend/src/components/menu/TimeSlotSelector.tsx) mantiene los controles y recibe el servicio de la API. Automático sigue activeSlot. Con el establecimiento cerrado muestra toda la carta y permite filtrar. La elección manual, incluido ver todo, sobrevive al cambio de servicio.
- [MenuGroups](../Frontend/src/components/menu/MenuGroups.tsx) utiliza las categorías, asignaciones y orden de la API. Se suprimieron previewCategory, la categoría vacía de almuerzos y los textos provisionales. [ProductCard](../Frontend/src/components/menu/ProductCard.tsx) y [product.ts](../Frontend/src/models/product.ts) muestran el precio COP obligatorio, incluido cero, el estado compartido entre franjas y la foto con su texto alternativo. Se distinguen referencia ausente y error de carga.
- [public-menu.ts](../Frontend/src/services/public-menu.ts) reutiliza la lectura validada de T01-A. Cada efecto inicia una lectura o programa la siguiente al vencer el intervalo comunicado entre asOf y nextChangeAt. La limpieza cancela temporizador y petición. Una respuesta tardía del efecto retirado no actualiza React. Una secuencia superior prevalece incluso con retroceso del reloj. A igualdad de secuencia se exige la misma revisión y un asOf posterior, con hasta siete dígitos fraccionarios. Un fallo y una carta sin fichas tienen mensajes distintos.
- Se retiró watchActiveSlot de [menu-schedule.ts](../Frontend/src/services/menu-schedule.ts). Las pruebas históricas conservan getActiveSlot. Se eliminó src/data/menu-preview.ts y se trasladó src/data/shared-products.ts a [tests/shared-products.ts](../Frontend/tests/shared-products.ts). La galería aún usa sus propios recursos. Contacto sigue sin cambios.
- [menu.css](../Frontend/src/styles/menu.css) reserva un alto de pantalla mientras la carta está ocupada y evita usar sus elementos cambiantes como ancla de desplazamiento. Al entrar por un ancla posterior se separa el ajuste de fuente de la primera inserción con document.fonts.ready. Se conserva la [dirección visual](DESIGN.md#L20).

### Evidencia de pruebas

| Comprobación | Resultado local |
|---|---|
| [Vitest](../Frontend/tests/unit/public-menu.test.ts) | 75/75. Ocho casos adicionales para orden temporal, revisión incompatible, retroceso de reloj, cancelación y éxito o fallo tardíos. [productos.test.ts](../Frontend/tests/unit/productos.test.ts) mantiene las 13 fichas y 34 asignaciones como datos de prueba. |
| [Playwright](../Frontend/tests/horario.spec.ts) | 128/128 Chromium a 320, 390, 768 y 1440 px. Dos recorridos nuevos por ancho. Selección manual de toda la carta con teclado, foco, orden y cambio de disponibilidad. Carga retenida, 503 sin muestras y vacío válido. |
| [Estabilidad](../Frontend/tests/estabilidad.spec.ts) | Primera ejecución con 120 éxitos y ocho fallos de CLS por el crecimiento de la carta. Reservar espacio corrigió la carta. Persistieron saltos intermitentes al entrar en galería hasta separar el ajuste tipográfico. Tras la corrección pasaron 24/24 mediciones adicionales, tres por sección y ancho. CLS máximo 0,0332 redondeado, límite original 0,1. |
| Comprobaciones estáticas | ESLint, tsc --noEmit, Vite y git diff --check satisfactorios. |

**Adaptación de pruebas.** [menu-api.ts](../Frontend/tests/menu-api.ts) sirve respuestas sintéticas solo en Playwright. Los recorridos en demo, horario, productos, estabilidad, inicio, privacidad, galeria y legal (.spec.ts) aíslan la consulta pública. Las pruebas de reloj avanzan hasta los cambios anunciados por la API. Los ensayos de fotos retienen o fallan las miniaturas contractuales. El precio ausente de la maqueta se sustituyó por un precio publicado comprobable en las tres franjas, pues el DTO exige un importe. Se conservan detalle, teclado, movimiento reducido, zoom y dimensiones 4:3.

**Integración sin interceptar respuestas.** Chromium con huso Asia/Tokyo, React en Vite y [PublicMenuHost](../Backend.Tests/Catalog/PublicMenuHost.cs) sobre Kestrel y SQLite físico temporal. HTTP 5173 a 5080 y HTTPS 5443 a 5444, en 390 y 1440 px. Se comparó el JSON de la petición completada por React con la lectura directa por proxy y con las tarjetas. Secuencia 7, A agotado a 0 COP en mañana y mediodía, Lunch disponible a 5 COP en mediodía. No aparecieron el retirado ni el borrador. Se comprobó el filtro HTTP y la restricción del proxy TLS. El certificado efímero fue rechazado por Chromium sin confianza. Para el ensayo HTTPS se autorizó únicamente su clave pública en el proceso de prueba y se mantuvo la verificación del proxy. Sin cambios en la confianza del sistema. El auxiliar temporal se corrigió para esperar la petición terminada y evitar leer el cuerpo de una petición cancelada por StrictMode.

**Anti-Slop · comprobación acotada.** PASS R-03 y R-37 por revisión de capturas a 390 y 1440 px, sin desbordamiento y con jerarquía, Nunito y cuadrícula de S6. PASS R-25 por contraste del acento sobre papel de 5,33 a 1 y texto secundario de 6,30 a 1. PASS R-26 y R-35 por selector, seguimiento, navegación y detalle operables con teclado en Chromium. PASS R-27 por carga, fallo y vacíos diferenciados. Sin nuevos recursos gráficos ni rediseño.

### Cierre técnico local de S9-T01

**T01-A y T01-B aprobadas técnicamente. T01 cerrada integralmente en local.** La regresión frontend terminó con **203/203 pruebas satisfactorias** (75 Vitest y 128 Playwright), 16 más que al cierre de T01-A (187) y 42 más que al inicio de S9 (161). Las 787 pruebas xUnit son evidencia heredada de S8. No se repitió la regresión para este cierre documental.

Se acreditó la integración efectiva de React y Vite por HTTP y HTTPS con Kestrel, SQLite físico temporal y datos sintéticos. Las comprobaciones en Chromium acreditaron la conservación visual y la accesibilidad de las interacciones probadas. Las 24 mediciones adicionales de estabilidad fueron satisfactorias, con un CLS máximo de 0,0332 redondeado. Se contabilizan aparte de la regresión.

**Observación para T02.** Coordinar la actualización periódica cada 60 segundos mientras la carta esté visible, el vencimiento de `nextChangeAt`, la recuperación de visibilidad y los reintentos. Evitar consultas superpuestas, conservar la selección manual y mantener la cancelación y el descarte de respuestas obsoletas según `sequence`, `revisionId` y `asOf`. T02 no iniciada.

**Límites.** SEG-30 continúa abierto globalmente. Se mantiene el límite de precisión de `sequence` de T01-A. Tras un fallo o una respuesta descartada no se programa un reintento. Queda pendiente la gestión integral de errores. Las fotos reales siguen pendientes de S10. La prueba con Kestrel distingue foto ausente y derivado no disponible. La carga correcta de imágenes se comprobó con recursos de prueba. Sin nueva ejecución del backend completo, CI remota, dispositivos físicos ni validación de producción.

## S9-T02-A · Coordinación de consultas y garantías temporales

El Tech Lead aprobó la evaluación, la subdivisión T02-A/B y el cierre técnico local de S9-T02-A. Rama `feature/sprint-09-menu-integration`, HEAD inicial `77e7f38`. Base de 203/203 pruebas frontend (75 Vitest y 128 Playwright).

### Decisiones ratificadas

El Tech Lead ratificó D06–D10. Siguen vigentes D01 y D02. La API es la única fuente comercial y se consulta cada 60 segundos mientras el documento esté visible.

- D06. Conservar en memoria la última carta aceptada ante fallos de actualización. La advertencia explícita corresponde a T02-B. Sin persistencia ni copia de contingencia de S11.
- D07. Al cumplirse cinco minutos desde la aceptación, los datos dejan de ser aptos para presentación. Un intento, descarte, error o cancelación no renueva ese plazo.
- D08. Sin confirmación posterior válida, al vencer nextChangeAt se desconoce el estado del servicio. Solo una lectura vigente puede indicar cierre.
- D09. Reintento manual inmediato y sondeo periódico. Sin reintentos automáticos adicionales. El botón queda para T02-B.
- D10. A los 15 segundos, invalidar y abortar la lectura completa, incluido el consumo del cuerpo y la validación. El agotamiento del plazo es recuperable.

### Coordinación e integración mínima

[watchPublicMenu](../Frontend/src/services/menu-coordinator.ts) concentra una petición vigente, un temporizador y una suscripción por montaje. La primera lectura visible se difiere a una microtarea para que la limpieza de StrictMode pueda invalidarla. Se usa performance.now() para las duraciones.

Cada inicio de lectura fija el siguiente sondeo a 60 segundos de ese inicio. Carga, cambio de servicio, regreso a visible y reintento satisfacen también el sondeo si coinciden. Los motivos que llegan durante una lectura se absorben sin acumular trabajo. El único temporizador atiende el primer vencimiento entre sondeo, servicio, vigencia comercial y tiempo máximo. Al finalizar se vuelve a calcular el próximo evento, incluso tras fallo o descarte. No se reproducen intervalos perdidos.

Se suma al inicio de la consulta la diferencia entre nextChangeAt y asOf, descontando de forma conservadora la duración de la lectura. Una referencia ya vencida deja el servicio sin confirmar y se consume una vez. La antigüedad comercial parte de la aceptación, independientemente de la franja. El temporizador puede marcar ambos vencimientos con una petición todavía pendiente. Se conserva la [comparación de T01](../Frontend/src/services/public-menu.ts) de sequence, revisionId y asOf hasta siete decimales. Se mantiene la limitación de precisión de sequence.

Al ocultar, se desprograma el temporizador y se invalida la petición antes de abortarla. Al volver, se vuelven a evaluar los dos plazos y se inicia una sola consulta. Al desmontar se retira también la suscripción. Los motivos de aborto hidden y unmounted no generan fallo comercial. Solo timeout clasifica el aborto como fallo recuperable. Se comprueba de nuevo el plazo al resolver la lectura, aunque el temporizador aún no haya podido ejecutarse. La identidad de la petición impide aceptar continuaciones invalidadas aunque el transporte ignore la cancelación.

[MenuSection](../Frontend/src/components/menu/MenuSection.tsx) mantiene la elección manual fuera del ciclo de lecturas. Una generación local invalida las esperas de fuentes sustituidas o posteriores al desmontaje. La integración retira los datos vencidos y conserva el filtro. [TimeSlotSelector](../Frontend/src/components/menu/TimeSlotSelector.tsx) omite la afirmación de servicio si es desconocido. No infiere el horario. Se conservan los estados de carga, vacío y fallo de T01.

**Frontera para T02-B.** MenuState distingue lastAccepted, acceptedAt (instante monotónico), usable, serviceKnown, pending y outcome (aceptación, descarte, fallo HTTP, transporte, JSON/contrato inválido o tiempo agotado). El coordinador expone retry y stop. Quedan pendientes la advertencia al conservar datos tras un error, el control de reintento y la presentación definitiva de actualización, antigüedad y servicio desconocido.

### Evidencia local

| Prueba | Garantía acreditada |
|---|---|
| [Vitest de T01 adaptado](../Frontend/tests/unit/public-menu.test.ts) | Misma frontera HTTP y orden. Se sustituyó la llamada al temporizador anterior por el ciclo real de aceptación, descarte y desmontaje. Se comprueba que una respuesta tardía no emite estado. |
| [Vitest del coordinador](../Frontend/tests/unit/menu-coordinator.test.ts) | Reloj simulado y promesas controladas. Coincidencia de plazos, reintentos, ocultación inicial y en curso, regreso, limpieza, aceptación a 14 999 ms, timeout a 15 000 ms, cuerpo tardío, fallos persistentes y recuperación. A los 300 000 ms de la aceptación caducan datos pese a fallos, descartes y lectura pendiente. El servicio vence también de forma independiente. |
| [Playwright](../Frontend/tests/menu-coordinator.spec.ts) | Vite de desarrollo con StrictMode, visibilidad simulada y 503. Una lectura inicial, conservación temporal, caducidad al volver y recuperación del filtro manual. En la compilación, cambio de precio al minuto sin perder foco, detalle abierto ni posición. Cuatro anchos. |
| Integración local | Chromium a 390 y 1440 px, React y Vite por HTTP 5173 a 5080 y HTTPS 5443 a 5444. [Kestrel de pruebas](../Backend.Tests/Catalog/PublicMenuHost.cs), SQLite físico temporal y datos sintéticos. Sin interceptar respuestas. En cada recorrido se observaron cuatro GET de React (inicio, cambio anunciado, minuto y regreso) y ninguno durante 61 segundos simulados de ocultación. El reloj fijo del servidor repitió la instantánea sin renovar el servicio. Se conservaron selección, fichas y precios. Chromium rechazó el certificado desconocido y la prueba HTTPS autorizó solo la clave efímera para ese proceso. |
| Regresión | **221/221 frontend** (85 Vitest y 136 Playwright Chromium), 18 más que T01. ESLint, tsc --noEmit, Vite y git diff --check correctos. Aparte, 24/24 mediciones adicionales de carta y galería a 320, 390, 768 y 1440 px, con CLS máximo de 0,0227 redondeado frente al límite 0,1. |

**Archivos afectados.** Bajo Frontend, se añadieron src/services/menu-coordinator.ts, tests/unit/menu-coordinator.test.ts y tests/menu-coordinator.spec.ts. Se modificaron src/services/public-menu.ts, src/components/menu/MenuSection.tsx, src/components/menu/TimeSlotSelector.tsx y tests/unit/public-menu.test.ts. El único cambio documental corresponde a docs/SPRINT-09.md.

**Cierre técnico local aprobado.** Al cierre de T02-A, la suite acumulada sumaba **1.008 pruebas** entre las 221 ejecutadas en el frontend y las 787 xUnit heredadas de S8. No se realizó una nueva ejecución integral de la suite ni se repitió la regresión para ese cierre documental.

**Limitación aceptada.** La cancelación lógica del cliente impide aplicar resultados invalidados, pero no garantiza que el servidor interrumpa el procesamiento de una petición ya recibida.

**Pendientes.** Al bloquearse el hilo o suspenderse la pestaña, la reevaluación se produce cuando el navegador vuelve a ejecutar el código. No se ensayó suspensión física, CI remota, Linux, dispositivos reales ni producción. SEG-30 continúa abierto globalmente. Se conservan los demás límites de T01 y S8.

## S9-T02-B · Presentación, recuperación y consolidación de T02

**El Tech Lead aprobó técnicamente T02-A y T02-B. S9-T02 queda cerrada integralmente en local.**

Base de T02-B verificada en `feature/sprint-09-menu-integration`, HEAD `9332bf6`, con T01 y T02-A aprobadas y 221/221 pruebas frontend. El único cambio local previo era `dev.ps1`.

### Correspondencia entre coordinación y presentación

Se acreditó el cumplimiento de D06–D10 y se mantuvieron D01 y D02. El [coordinador de T02-A](../Frontend/src/services/menu-coordinator.ts) se conservó sin cambios. Solo él consulta `GET /api/menu`, controla los plazos y acepta o descarta respuestas. React presenta los estados que recibe y distingue entre servicio abierto, cerrado y desconocido.

| Estado recibido | Presentación y acción |
|---|---|
| Sin lectura aceptada | Carga con estado accesible. Ante fallo, mensaje sin detalles internos y botón Reintentar. Solo una carta aceptada puede indicar carta o franja vacía. |
| `usable` y lectura pendiente | Se mantienen las fichas y se marca la región de resultados con `aria-busy`. El sondeo ordinario transcurre sin anuncios repetidos. |
| `usable` tras fallo o descarte | Se conserva en memoria la última carta con alerta sobre precios y disponibilidad. Por precaución también se advierte ante el primer descarte. Solo una aceptación retira el aviso. |
| Servicio sin confirmar | Si vence `nextChangeAt`, se comunica que se desconoce si está abierto. Se puede filtrar la carta todavía válida. El cierre requiere confirmación del servidor. |
| `lastAccepted` sin `usable` | A los cinco minutos se retiran fichas, filtros y servicio, incluso con consulta en curso. Aparece el aviso de caducidad. La próxima aceptación recupera la selección manual o el seguimiento automático. |

Reintentar invoca `retry` de inmediato. Durante la lectura, el botón conserva el foco, muestra «Consultando…» y bloquea activaciones con `aria-disabled` y una guarda del evento. Continúan el sondeo a 60 segundos desde cada inicio visible, la consulta al volver y el límite de 15 segundos. Ocultar o desmontar cancela sin generar un fallo. Un timeout habilita la recuperación. No se añadieron temporizadores, reintentos automáticos ni almacenamiento.

Las fichas conservan la identidad por producto. Si cambia de categoría, se recuperan detalle y foco por identificador. Si desaparece el elemento enfocado, se lleva el foco al reintento disponible o a la franja seleccionada. Se respeta el foco fuera de la carta.

### Validación local

- **Regresión final de 241/241** con 85 Vitest y 156 Playwright Chromium. Son 20 pruebas más que al cierre de T02-A, 38 más que al inicio de T02 y 80 más que al inicio del Sprint 9. ESLint, TypeScript sin emisión, compilación Vite y `git diff --check` correctos. Las 787 xUnit de S8 son evidencia heredada. Las 1.028 pruebas acumuladas no se ejecutaron juntas. La regresión no se repitió para el cierre documental.
- **Escenarios controlados.** Se reutilizaron las pruebas de coordinación, carga, vacío y franjas. Se adaptó el recorrido StrictMode de visibilidad, 503 y vencimientos. Cinco recorridos nuevos en cuatro anchos suman 20 pruebas. Cubren fallo inicial, teclado, activaciones consecutivas, timeout y recarga sin contingencia, descarte y cierre con igual secuencia, caducidad a 300 000 ms con lectura pendiente, recuperación periódica sin interacción y traslado o retirada de una ficha enfocada. Se usaron rutas simuladas y reloj de Playwright.
- **Estabilidad.** En la primera regresión pasaron 154/156. Al caducar, la galería entraba en pantalla y el aviso cambiaba de posición. El CLS llegó a 0,1476 a 768 px y 0,1635 a 1440 px. Se amplió en 2 rem el espacio reservado sin selector. Se mantuvo el límite de 0,1. Máximo final de 0,0715 redondeado. Otras 48/48 mediciones satisfactorias cubrieron carga de carta y galería, advertencia y ciclo de caducidad y recuperación a 320, 390, 768 y 1440 px.
- **Revisión visual y Anti-Slop durante la implementación.** Capturas de teléfono y escritorio en Chromium. Mensajes breves en español, sin diagnósticos internos (R-02, R-15, R-16, R-36, R-38). Colores de S6, contraste del botón superior a 5:1 y altura mínima de 46 px (R-03, R-25, R-37, R-39). Se comprobaron teclado, foco, avisos, vacíos y recuperación (R-26, R-27, R-35). Revisión limitada a la carta.
- **Integración efectiva.** React y Vite con [Kestrel de pruebas](../Backend.Tests/Catalog/PublicMenuHost.cs) y SQLite físico temporal, sin interceptar las respuestas. HTTP de 5173 a 5080 y HTTPS de 5443 a 5444, a 390 y 1440 px. Chromium rechazó inicialmente el certificado desconocido. La prueba autorizó su clave efímera solo para el proceso. Con datos sintéticos se contrastaron categorías, fichas, precios y disponibilidad con la API. Al vencer el servicio, la instantánea repetida dejó el aviso y el servicio desconocido. Al adelantar cinco segundos el reloj de pruebas del servidor, el reintento confirmó mediodía con `sequence` 7 sin cambiar los productos. Se retiró el aviso y se conservaron la elección manual y el foco.

### Inventario y límites

Ocho rutas de T02-B. Se modificaron `Frontend/src/components/menu/MenuSection.tsx`, `Frontend/src/components/menu/MenuGroups.tsx`, `Frontend/src/components/menu/ProductCard.tsx`, `Frontend/src/components/menu/TimeSlotSelector.tsx`, `Frontend/src/styles/menu.css`, `Frontend/tests/menu-coordinator.spec.ts` y `docs/SPRINT-09.md`. Se añadió [Frontend/tests/menu-recovery.spec.ts](../Frontend/tests/menu-recovery.spec.ts).

SEG-30 permanece abierto globalmente. Se conservan los límites de precisión de `sequence`, cancelación del lado cliente, suspensión del navegador y demás pendientes de S8 y T01. Las fotos reales corresponden a S10. Sin pruebas con lector de pantalla, dispositivos físicos, Linux, CI remota ni producción. Se preservaron `dev.ps1` y el stash `78ceefb`. T03 no iniciada.

## S9-T03-A · Contratos privados y coordinación de sesión

**S9-T03-A aprobada técnicamente en local.** El Tech Lead ratificó D11–D14 y aprobó la división T03-A/B. Rama `feature/sprint-09-menu-integration`, HEAD inicial `078b26e`. T01 y T02 cerradas. Base de 241 pruebas frontend más 787 xUnit heredadas. Se preservaron el cambio previo en `dev.ps1` y el stash `78ceefb`.

### Transporte y coordinación

[auth-http.ts](../Frontend/src/services/auth-http.ts) implementa los cuatro contratos de [autenticación](API-CONTRACTS.md#L75) y valida en tiempo de ejecución los [DTO](API-DTO.md#L48), el estado HTTP, el tipo de contenido y los errores. Exige HTTPS y solicitudes del mismo origen. Usa las cookies del navegador, desactiva la caché y rechaza redirecciones. Solo el POST de login envía usuario y contraseña. El cliente no lee las cookies HttpOnly.

[admin-session.ts](../Frontend/src/services/admin-session.ts) centraliza la sesión en una instancia por documento, sin renovación automática de la sesión, sondeos periódicos ni almacenamiento persistente. T03-B dispone de `subscribe`, `snapshot`, `check`, `suspend`, `login`, `logout` y `retryAfter`. La última desuscripción suspende e invalida las continuaciones. La raíz deberá comprobar al entrar y volver, y suspender al ocultarse o salir. No se conectaron eventos ni componentes.

Solo `canPresent` sobre el estado autenticado habilita contenido privado. Es el único estado que expone identidad y permisos. `can` representa por separado `edit`, `publish` y `availability`. Restaurar exige edición y publicación. El servidor conserva la autorización y el vencimiento absoluto. El DTO no informa cuándo expira la sesión.

| Situación | Resultado para la futura vista |
|---|---|
| Entrada, suspensión o comprobación | Sin capacidades visibles. Las comprobaciones coincidentes comparten trabajo. Un 200 válido de sesión habilita la identidad salvo intención de cierre. |
| Login | Se excluyen acciones incompatibles. Un 401 del POST comunica rechazo genérico. Un 401 de sesión indica ausencia o pérdida si antes había una identidad comprobada. |
| Solicitud y límites | Se distinguen `invalid_request` e `invalid_csrf`. Ante 429 de login se respeta el plazo válido de Retry-After incluso si el cuerpo es ilegible. No se programa otro intento. |
| Incertidumbre | 403 conserva el motivo de permiso insuficiente. [503](SPRINT-08.md#L827), transporte y respuesta inválida bloquean la presentación sin asumir anonimato ni cerrar sesión. La acción explícita `check()` consulta GET /api/auth/session antes de admitir otra transición. |
| Cierre | Se ocultan capacidades desde el inicio. Solo 204 confirma el POST, incluso si falla la renovación posterior del token. Tras cierre incierto, un 401 acredita ausencia, un 200 habilita solo reintentar el cierre y un fallo mantiene el bloqueo. |

El token antiforgery se obtiene en memoria antes de escribir y se envía en una única cabecera `X-CSRF-TOKEN`. Se renueva tras login o cierre confirmado. Una comprobación o suspensión descarta el token anterior. Ante CSRF inválido en login se solicita otro token. En cierre se reconcilia primero y se obtiene otro token antes del nuevo intento explícito. Ningún POST se repite automáticamente.

El coordinador excluye escrituras incompatibles, cancela lecturas e invalida resultados de generaciones anteriores. Espera la finalización local de una escritura en curso antes de consultar de nuevo, incluso tras desmontar la vista. La intención de cierre y el plazo de espera solo se mantienen en el documento actual.

**Limitación aceptada.** Tras perder una respuesta, la reconciliación comprueba la sesión en ese instante. No permite descartar por completo que el servidor procese la solicitud más tarde.

### Evidencia local e inventario

- [auth-http.test.ts](../Frontend/tests/unit/auth-http.test.ts) cubre transporte, rutas, datos enviados, respuestas inválidas y errores contractuales.
- [admin-session.test.ts](../Frontend/tests/unit/admin-session.test.ts) cubre combinaciones de permisos, identidad, recuperación, cuotas, tokens tardíos, exclusión de POST, suspensión, desuscripción y reconciliación.
- **Garantías administrativas acreditadas por simulación.** Vitest utilizó datos sintéticos, transporte simulado, promesas controladas y relojes deterministas. Se comprobó D13 al reconciliar un cierre incierto con una sesión vigente. Se conservó la intención de cierre y solo se habilitó un nuevo intento explícito, sin restaurar automáticamente el acceso privado.
- **261/261 frontend** con 105 Vitest y 156 Playwright Chromium. Se añadieron 20 pruebas Vitest respecto al cierre de T02. El incremento desde el inicio del Sprint 9 es de 100 pruebas. La regresión existente incluye carta pública y documentos legales. ESLint, TypeScript sin emisión, Vite y `git diff --check` satisfactorios. Las 787 xUnit heredadas de S8 elevan el total acumulado a 1.048 sin nueva ejecución integral. No se repitió la regresión para este cierre documental.
- Cuatro archivos nuevos enlazados arriba y un único archivo modificado, `docs/SPRINT-09.md`. Sin cambios en la aplicación pública, backend, proxy, contratos ni dependencias.

**Al cierre de T03-A** se reservaron para T03-B el procesamiento de `Set-Cookie`, la navegación, el ciclo de vida en React y la integración HTTPS efectiva.

No se acreditan detección inmediata de revocaciones, otras pestañas, dispositivos físicos, CI remota ni producción. El [inventario de privacidad](API-CONTRACTS.md#L79) deberá actualizarse antes de activar el editor. SEG-30 sigue abierto globalmente.

## S9-T03-B · Entrada administrativa y consolidación de T03

**El Tech Lead aprobó técnicamente S9-T03-A y S9-T03-B. S9-T03 queda cerrada integralmente en local.**

Base en `feature/sprint-09-menu-integration`. HEAD `25587f5` coincidió con la rama remota consultada mediante `ls-remote`. T01 y T02 cerradas, T03-A aprobada. Base de 261 pruebas frontend y 787 xUnit heredadas.

### Cumplimiento de D11–D14

- **D11.** [main.tsx](../Frontend/src/main.tsx) resuelve la ruta exacta `/admin` antes de los documentos legales. Mantiene StrictMode y la navegación pública sin enlaces al panel. HTTP muestra el requisito de HTTPS sin formulario ni llamadas privadas. La autorización corresponde al servidor.
- **D12.** [AdminPage](../Frontend/src/components/admin/AdminPage.tsx) consume el coordinador de T03-A con `useSyncExternalStore`. Solo `canPresent` permite mostrar la identidad comprobada y sus permisos. `can` evalúa `edit`, `publish` y `availability` por separado. Restaurar una revisión histórica exige conjuntamente `edit` y `publish`. La vista informa de las capacidades concedidas sin ofrecer operaciones comerciales. Al comprobar, perder o cerrar la sesión y ante incertidumbre, React retira el contenido privado del DOM. Si hay incertidumbre, ofrece «Comprobar sesión». El 503 no inicia un cierre.
- **D13.** El 204 confirma el cierre. Si se pierde la respuesta, la comprobación con 401 presenta el formulario sin atribuir éxito al POST. Con 200 se conserva la intención de cierre y solo se permite otro intento explícito, sin restaurar automáticamente el panel. Con 503 se mantiene el bloqueo. No se repiten escrituras automáticamente.
- **D14.** Se comprueba al montar y volver a visible. Al ocultar o abandonar el documento se suspende el coordinador y se fuerza la actualización del DOM antes de congelarlo. Al restaurar desde caché, `pageshow` comprueba si aún falta reanudar. La limpieza elimina los escuchadores y la suscripción. Sin sondeos periódicos ni sincronización entre pestañas.
- [LoginForm](../Frontend/src/components/admin/LoginForm.tsx) usa campos nativos con autocompletado y borra la contraseña al enviar. El botón refleja el envío y la espera de `Retry-After`. El temporizador solo vuelve a habilitar el botón. Se distingue el rechazo genérico de la solicitud inválida, el fallo de antiforgery y la pérdida de sesión. El foco pasa al usuario, al título de la sesión o a la acción de recuperación según el resultado.

### Evidencia real de integración local

Prueba adicional fuera de la suite con React, Vite en desarrollo (HTTPS 5443), Kestrel (HTTPS 5444), [host de autenticación de S7](../Backend.Tests/Authentication/AuthenticationHost.cs) y SQLite físico temporal. Se usó un programa auxiliar temporal, sin modificar el proxy ni el backend. Usuarios sintéticos y dos contextos de navegador aislados a 390 y 1440 px. Sin interceptar las respuestas. El navegador de control rechazó el certificado desconocido. Solo el proceso de prueba autorizó la clave efímera y Node recibió el certificado temporal. Sin cambios en la confianza del sistema.

| Recorrido | Resultado observado |
|---|---|
| Entrada y StrictMode | La primera prueba detectó dos consultas iniciales en un montaje. Se trasladó el inicio al efecto posterior a la suscripción, sin modificar el coordinador aprobado en T03-A. En las repeticiones hubo una consulta por entrada en ambos anchos. Se comprobó la recarga sin sesión y con sesión, rechazo genérico y acceso válido. |
| Cookies y antiforgery | Las cuatro rutas respondieron con `no-store`. El navegador procesó dos cabeceras `Set-Cookie` en el inicio de sesión y otras dos al cerrar. Las cookies `__Host-BWL.Auth` y `__Host-BWL.Antiforgery` eran de sesión, HttpOnly, Secure, SameSite Strict, ruta raíz y host local. JavaScript no veía cookies. Al comprobar la sesión, `localStorage` y `sessionStorage` estaban vacíos. Se comprobó la obtención del token antiforgery, su envío mediante `X-CSRF-TOKEN` y su renovación tras cada cambio de identidad. Tras cerrar y renovar el token solo quedó la cookie antiforgery. |
| Revocación individual y concurrencia | Tras el 204, la recarga devolvió 401 y el segundo contexto conservó acceso. Una consulta de solo lectura a SQLite confirmó una sesión revocada y una activa. En otra sesión se invocó el cierre programáticamente sobre el coordinador durante una comprobación en el navegador. Se observó comprobación, cierre y anonimato sin reaparición del panel. |
| Expiración absoluta, permisos y desactivación | Se adelantó nueve horas el reloj de tickets de prueba. La recarga devolvió 401. Tras ingresar de nuevo y conceder publicación mediante el servicio de seguridad, la sesión anterior recibió 401. El nuevo acceso mostró edición, publicación y restauración. Desactivar la cuenta antes de regresar por historial produjo 401 y retiró el acceso. |
| Historial y visibilidad | Chromium sin caché de navegación recargó al volver. Chrome con caché habilitada registró `pagehide`, ocultación, regreso visible y `pageshow` con `persisted=true`. La lista de permisos ya estaba ausente al ocultarse y al restaurar. El regreso con sesión vigente produjo una sola consulta. Se repitió la restauración con la cuenta desactivada. Cambiar de pestaña en modo sin interfaz no produjo ocultación por sí solo. |

### Pruebas controladas y regresión

[admin.spec.ts](../Frontend/tests/admin.spec.ts) añade siete recorridos en cuatro anchos (320, 390, 768 y 1440 px). HTTP se comprobó contra la compilación local. En los otros recorridos se sirvió esa compilación en un origen HTTPS simulado con respuestas controladas. Se probaron esperas, doble activación, pérdida de respuestas, datos inválidos, 400, 401, 403, 429, 503, cierre incierto, permisos, ausencia de contenido privado durante la comprobación y lecturas tardías con eventos simulados. Estas pruebas no acreditan cookies reales.

**Regresión frontend de 289/289** con 105/105 Vitest y 184/184 Playwright Chromium. Se conservaron las pruebas de T03-A, carta, navegación y documentos legales. El incremento fue de 28 pruebas respecto a T03-A, 48 durante T03 y 128 desde el inicio del Sprint 9. Las 787 xUnit de S8 son evidencia heredada. La suite acumulada suma 1.076 pruebas sin una nueva ejecución integral. No se repitió la regresión para este cierre documental.

ESLint, TypeScript sin emisión, Vite y `git diff --check` satisfactorios. El CLS máximo redondeado fue de 0,000343 en la entrada administrativa inicial y de 0,0718 en los escenarios públicos medidos. Se conservó el límite aprobado de 0,1.

### Revisión visual y Anti-Slop

**Revisión Anti-Slop satisfactoria.** Se inspeccionaron capturas de acceso en tamaños de teléfono y escritorio, además de sesión activa e incertidumbre en tamaño de teléfono. Se aplicó [DESIGN](DESIGN.md#criterios) antes de construir la vista. La revisión se limita a la nueva página.

**Controles obligatorios**

- R-02. Mensajes en español sin rayas largas.
- R-03. La cabecera admite salto de línea y el formulario cabe a 320 px.
- R-17. Sin indicadores numéricos ficticios.
- R-18. Sin testimonios.
- R-23. Se reutiliza la marca tipográfica aprobada.
- R-24. El enlace de marca llevó a la portada en la prueba de historial.
- R-25. Tinta y acento sobre papel conservan los contrastes de S6, 15,71 y 5,33 a 1.
- R-26. Envío, comprobación y cierre conectados al coordinador.
- R-27. Se probaron espera, error y cuenta sin permisos.
- R-28. Sin preguntas frecuentes.
- R-32. Tab y Enter recorrieron la entrada y el cierre con foco visible.
- R-33. Se modificaron directamente los componentes y la hoja de estilo.
- R-34. Se conserva el tema claro único.
- R-35. Playwright ejercitó los campos y acciones. El recorrido HTTPS incluyó la marca.
- R-36. Los mensajes no identifican la causa del rechazo ni prometen una protección adicional.
- R-37. Dirección visual de S6 y alcance funcional aprobados.
- R-38. Identidad y permisos provienen de la sesión comprobada.
- R-39. Etiquetas visibles, controles nativos de al menos 44 px, estados y foco. Se mantienen idioma, título, regiones y zoom.
- R-40. Sin medios nuevos. Se midió la estabilidad durante la carga inicial.

**Propósito de los recursos**

- R-01. Fondo plano de papel.
- R-04. Las acciones se identifican por texto, sin iconos.
- R-06. Nunito local da continuidad a la carta pública.
- R-07. Sin trama decorativa.
- R-08. Sin flechas añadidas.
- R-09. El encabezado identifica la sección sin insignias.
- R-10. Sin transparencias superpuestas.
- R-12. Los filetes separan la cabecera sin sombras.
- R-13. Sin resplandores.
- R-14. Lista de permisos en lectura vertical, sin tarjetas.
- R-19. Sin animaciones que retrasen la retirada de información.
- R-22. Sin ilustraciones.

**Dirección y ritmo**

- ENERGY 2, RHYTHM 2 y MOTION 1, según la lectura previa de S6.
- La composición mantiene baja intensidad, ritmo regular y cambios inmediatos.
- Una acción principal por estado interactivo.
- El espacio separa cabecera, campos, acción y mensaje.
- El rojo tomate identifica la acción y el foco.
- La cursiva de Love y los filetes repiten el motivo público.
- La referencia previa fue el sistema visual documentado, con controles adaptados al acceso.

**Calidad y coherencia**

- C-1. El ancho de 25 rem mantiene juntos los campos y mensajes.
- C-2. Todas las acciones tienen destino comprobado.
- C-3. La sesión solo muestra identificador, permisos y cierre.
- C-4. Teclado y cuatro anchos probados en Chromium.
- C-5. Los datos sintéticos están limitados a las pruebas.
- R-05. Una columna para una tarea por vez.
- R-11. Controles rectangulares con esquinas de 0,375 rem.
- R-15. Las acciones nombran la operación de sesión.
- R-16. Mensajes operativos sin publicidad.
- R-20. Se conserva la relación tipográfica entre la marca y sus filetes.
- R-21. Papel claro según S6.
- R-29. Se reutilizan los colores existentes.
- R-30. Composición derivada de la propia aplicación.
- R-31. Cabecera común para orientación y una lista simple para distinguir permisos de acciones.

### Inventario y limitaciones

Se modificaron `Frontend/src/main.tsx` y `docs/SPRINT-09.md`. Se añadieron `Frontend/src/components/admin/AdminPage.tsx`, `Frontend/src/components/admin/LoginForm.tsx`, `Frontend/src/styles/admin.css` y `Frontend/tests/admin.spec.ts`. Sin eliminaciones. Se preservaron T03-A, backend, contratos, proxy, dependencias, `dev.ps1` y el stash `78ceefb`.

**Limitaciones aceptadas.** La revocación remota se conoce al volver a comprobar la sesión. Tras perder una respuesta, la reconciliación no descarta por completo el procesamiento remoto tardío. La intención de cierre se conserva en el documento actual, sin garantía de persistencia entre documentos o pestañas. La restauración mediante back-forward cache se acreditó en Chrome. El resultado no se generaliza a otros navegadores.

**Pendientes.** Falta validar en dispositivos físicos, lectores de pantalla, CI remota y producción. Actualizar el inventario de privacidad sigue siendo condición previa a la activación del editor. SEG-30 permanece abierto globalmente. T04 no iniciada.

## ENV-01 a ENV-03 · Cierre del entorno Development

**El Tech Lead aprobó integralmente las tres intervenciones locales.** El [procedimiento de instalación y uso cotidiano](ARQUITECTURA.md#entorno-local-de-development-en-windows) recoge los comandos de las dos utilidades externas.

- **ENV-01.** Tras sustituir la carta de demostración por `GET /api/menu`, el arranque observado en Production apuntaba a una carpeta y base SQLite locales inexistentes. EF Core informó del error de conexión 20004 y la carta devolvió 503. Se aisló Development en `%LOCALAPPDATA%\BakedWithLove-Dev` con permisos NTFS privados. Se corrigió la receta que terminaba en `AddAdministrativeIdentity` y se aplicaron explícitamente las cuatro migraciones hasta `AddCommercialOperations`, incluidas las de sesiones y operaciones. Se inicializó Data Protection con DPAPI y se dio de alta al administrador sintético de forma interactiva.
- **ENV-02.** Se validó HTTPS entre Firefox, Vite y Kestrel con la autoridad local y el perfil dedicado. Con el almacenamiento listo y antes de publicar, el 503 `publication_unavailable` era el resultado esperado por ausencia de revisión vigente.
- **ENV-03.** En SQLite desechable se ensayaron cancelación, interrupciones, recuperación de recibos y rechazo de permisos insuficientes, borrador ajeno y publicación inesperada. En Development, el Tech Lead retomó el borrador de versión 10 sin duplicar productos, confirmó la primera publicación y recibió 204 al cerrar sesión. Se usaron las API comerciales sin inserciones directas en SQLite.

**Reinicio efectivo.** Tras detener ambos servidores y arrancarlos mediante el nuevo lanzador, se conservó la revisión `5f6826d1-1582-4330-96ac-c41d41d4d612`, secuencia 1, sin borrador activo. SQLite, Kestrel y Vite coincidieron en diez productos únicos, cinco categorías, precios, franjas, horario regular sin excepciones, dos agotados y `StockVersion` 0. Coincidieron los doce recibos (un borrador, diez altas y una publicación) y la huella de las diez tablas comerciales antes y después del reinicio. Historial de migraciones 4/4, integridad SQLite correcta y cero infracciones de claves foráneas.

Kestrel respondió 200 en `/api/health`, `/api/ready` y `/api/menu`. Vite devolvió 200 en salud y carta. Ambos aceptaron la cookie antiforgery anónima anterior al reinicio sin sustituirla y emitieron nuevos tokens de solicitud. El control sin cookie generó una nueva. Se conservaron los metadatos del anillo y su inventario.

**Aceptación manual.** Computer Use interrumpió la comprobación porque no admitía aplicar su política de URL en ese navegador de Windows. Esta limitación de la herramienta no acredita un defecto de la aplicación. El Tech Lead confirmó la apertura con `-Abrir` en Firefox dedicado sin advertencias de seguridad, el renderizado de React y la navegación entre mañana (6), mediodía (6), tarde (4) y toda la carta (10). Algunas fichas pertenecen a varias franjas. También confirmó el inicio y cierre de sesión administrativa tras reiniciar.

**Límites.** La intervención aporta evidencia operativa local sin nueva ejecución de regresión. Continúan pendientes la recuperación física, la CI remota, la validación en producción y los demás límites de T03. SEG-30 sigue abierto globalmente. T04 no iniciada.
