# Sprint 9 · Carta pública y editor privado

Rama `feature/sprint-09-menu-integration`. Inicio en `3fda736` tras integrar el PR #8. [Regresión heredada de S8](SPRINT-08.md#L835) de 948/948 en Windows, con 787 xUnit, 41 Vitest y 120 Playwright. Se mantiene el [orden original](ROADMAP.md#L123) y el [criterio de aceptación entre dispositivos](GESTION-CARTA.md#L76).

## Decisiones ratificadas por el Tech Lead

- D01. La API será la única fuente comercial de la carta. Ante un fallo nunca se recurrirá a la demostración. T01-B hará la transición visible.
- D02. T02 actualizará la carta cada 60 segundos mientras esté visible, sin consultas superpuestas y conservando la selección manual. Se mantienen las [reglas de visibilidad y cambio de servicio](ARQUITECTURA.md#L249).
- D03. T04 guardará las fichas secuencialmente, identificará los resultados parciales y conservará los cambios pendientes.
- D04. T03 definirá la entrada administrativa diferenciada de la navegación pública.
- D05. Se conservará la identidad visual aprobada en S6. El editor administrativo tendrá una evaluación específica antes de construirlo.

## S9-T01-A · Tipado, lectura y adaptación

El Tech Lead aprobó la subdivisión de T01 y la implementación técnica local de T01-A. T01-B queda pendiente de autorización.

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
- La interfaz sigue usando menuPreview. No se verificó la presentación de datos reales ni la descarga de fotografías. T01-B queda pendiente de autorización para integrar la selección y proteger el estado React de respuestas superadas. T02 completará la coordinación y los estados de consulta.
- No se ejecutó una regresión integral del backend, CI remota ni validación de producción. Se mantienen los [riesgos y límites de S8](SPRINT-08.md#L829), incluido SEG-30 abierto globalmente.
