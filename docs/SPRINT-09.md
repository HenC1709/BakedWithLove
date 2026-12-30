# Sprint 9 · Carta pública y editor privado

Rama `feature/sprint-09-menu-integration`. Inicio en `3fda736` tras integrar el PR #8. [Regresión heredada de S8](SPRINT-08.md#L835) de 948/948 en Windows, con 787 xUnit, 41 Vitest y 120 Playwright. Se mantiene el [orden original](ROADMAP.md#L123) y el [criterio de aceptación entre dispositivos](GESTION-CARTA.md#L76).

## Decisiones ratificadas por el Tech Lead

- D01. Desde T01-B, `GET /api/menu` es la única fuente comercial de la carta pública. Ante un fallo no se recurre a datos de demostración.
- D02. T02 actualizará la carta cada 60 segundos mientras esté visible, sin consultas superpuestas y conservando la selección manual. Se mantienen las [reglas de visibilidad y cambio de servicio](ARQUITECTURA.md#L249).
- D03. T04 guardará las fichas secuencialmente, identificará los resultados parciales y conservará los cambios pendientes.
- D04. T03 definirá la entrada administrativa diferenciada de la navegación pública.
- D05. Se conservará la identidad visual aprobada en S6. El editor administrativo tendrá una evaluación específica antes de construirlo.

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
