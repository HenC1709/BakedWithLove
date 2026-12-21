# Sprint 8 · API de catálogo

## S8-T01 · Evaluación técnica previa de GET /api/menu

Evaluación inicial aprobada. El Tech Lead aprobó después la evaluación de T01 y autorizó exclusivamente su implementación. Ver [resultados](#implementación-y-validación-local). Rama `feature/sprint-08-catalog-api`, HEAD `6fb729d`, stash `78ceefb`. Las [496 pruebas de S7](SPRINT-07.md#validación-integral) son referencia histórica. La evaluación inicial fue estática.

**Dictamen.** Viable con el esquema actual. La prueba de [secuencia](../Backend.Tests/Data/PublicSequenceTests.cs) acredita el patrón de aislamiento, pero todavía falta probar el cuerpo HTTP completo. No se necesita T06 para leer. Las pruebas pueden preparar estados sintéticos directamente en SQLite.

### Decisiones aprobadas

- Aplicar [HTTP](API-CONTRACTS.md#lectura-pública) y [DTO](API-DTO.md#lectura-pública). Solo la ausencia de `slot` significa todas. Admitir exactamente un valor literal morning, midday o afternoon. Aplicar el 400 invalid_request de valor desconocido a vacío, repetido, números y variantes de mayúsculas. Validar antes de consultar.
- El contrato no precisa categorías vacías. Devolver solo las representadas en la selección, sin repetir, con nombres y orden de [product.ts](../Frontend/src/models/product.ts). Conservar la categoría editorial aunque el producto pertenezca a varias franjas. Sin resultados, ambos arrays vacíos.
- Usar Kestrel para esta tarea como excepción aprobada al [roadmap](ROADMAP.md). Aplicar Cache-Control no-store para evitar reutilizar existencias o servicio obsoletos.

### Lectura consistente y criterios de aceptación

1. Registrar GET público en Program junto a las rutas públicas. [EditorialAccess](../Backend/Features/Authentication/EditorialAccess.cs) delimita las rutas privadas y [EditorialAuthentication](../Backend/Features/Authentication/EditorialAuthentication.cs) omite la lectura de cookies fuera de ellas. No resolver sesión, permisos, antiforgery ni readiness como requisito del menú. No cambiar los controles privados.
2. Seguir [ARQ-03](MODELO-DATOS.md#arq-03--lecturas-públicas-consistentes). Contexto EF por petición, conexión abierta por EF con [SqliteStorage](../Backend/Data/SqliteStorage.cs), WAL y caché privada. Iniciar en esa conexión SqliteTransaction diferida y asociarla mediante UseTransactionAsync antes del primer SELECT. Proyectar juntos PublishedRevisionId y Sequence de SiteState único Id 1. Esta consulta fija la instantánea. Sin lecturas previas de contenido, consultas paralelas, segundo contexto ni cachés por componente.
3. Tomar una sola muestra UTC de TimeProvider al fijar el estado, usarla para asOf y evaluar con ese mismo instante. asOf indica evaluación, no fecha de publicación ni de commit. Exigir puntero no vacío, distinto del borrador, secuencia no negativa y revisión apuntada con PublishedAtUtc. Nunca elegir por MAX(fecha), recurrir al historial o sustituir por un borrador.
4. [RevisionMapping](../Backend/Data/RevisionMapping.cs) ya verifica la fase, agrupa franjas por revisión y producto y ordena por Position y ProductId. ReadPublished y ReadSchedule son síncronos y HasStock solo indica existencia. Proponer materialización asíncrona con cancelación y construcción compartida con los lectores existentes. Cargar en bloque ProductId y Status de Availability para las entradas de esa revisión, usar el mismo mapa para validar existencia y proyectar. Sin N+1, valores iniciales, inferencias desde StockVersion ni joins que oculten ausencias. Validar la publicación completa antes del filtro, incluidas referencias de producto, franjas, horario y fotos usadas por fichas visibles.
5. Reutilizar [MenuRevision.VisibleProducts](../Backend/Features/Publishing/MenuRevision.cs) sobre la revisión rehidratada. Solo Included, una ficha por producto, todas sus asignaciones en orden morning, midday, afternoon. Retirar en borrador no altera lo público. Una ficha retirada publicada sigue oculta aunque tenga stock. Conservar soldOut, precio cero explícito y orden editorial incluso con el servicio cerrado. Un filtro válido sin coincidencias devuelve 200.
6. Construir DTO explícitos según el [ejemplo](API-CONTRACTS.md#ejemplo-de-respuesta-de-menu). Identificadores opacos, nombres y enums camelCase, horas HH:mm, fecha local ISO y sellos UTC. Omitir opcionales desconocidos sin eliminar nulos obligatorios. Foto ausente da null. Con referencia válida y validada, solo id, alt y URLs públicas por id y tamaño. Servir derivados corresponde a S10. Excluir StorageKey, autor, versiones privadas, trazas, estados editoriales y datos de sesión. Materializar todo antes de confirmar y liberar la transacción. Serializar después, sin acceso diferido.
7. Ante estado ausente, puntero inválido, datos incompatibles, stock faltante o desconocido, horario inválido, foto referenciada inexistente o sin validar, fallo de apertura, lectura o timeout SQLite, descartar el resultado y responder 503 publication_unavailable. Usar ProblemDetails con status, title y code sin detalles internos. Acotar la traducción a errores de almacenamiento y validación conocidos. Propagar cancelación del cliente. No migrar, sembrar ni reparar. Revisar apertura sin creación en la ruta pública porque la configuración actual no especifica Mode y una base ausente no debe crearse en un GET. No condicionar una carta sin fotos al volumen de imágenes.

### Horario

[BusinessSchedule](../Backend/Features/Scheduling/BusinessSchedule.cs) ya resuelve America/Bogota y [ServiceDay](../Backend/Features/Scheduling/ServiceDay.cs) los límites. Proponer una sobrecarga Evaluate(DateTimeOffset) y delegar en ella desde Evaluate(TimeProvider). Conservar semanal habitual domingo 0 a sábado 6 y aplicar la excepción local solo a today, incluso si cambia un solo corte. No usar Regular como sustituto de datos faltantes.

Apertura inclusiva, cierre exclusivo, corte exacto inicia la nueva franja. En cierre completo, cuatro horas nulas. Fuera de horas se conservan las efectivas. En ambos casos isOpen false y activeSlot null. nextChangeAt es el primer evento futuro efectivo en UTC, apertura, corte dentro del servicio, cierre o medianoche local. No cambia sequence por el reloj. Ver [ejemplos y herencia](API-DTO.md#jornada-habitual-y-excepciones) y [pruebas previas](../Backend.Tests/Scheduling/BusinessScheduleTests.cs).

### Infraestructura

- **Kestrel recomendado.** Seguir [AuthenticationHost](../Backend.Tests/Authentication/AuthenticationHost.cs) con puerto efímero, cliente HTTP real, reloj controlado y SQLite temporal por prueba. Separar siembra de catálogo de cuentas y claves. Compartir el registro de rutas con Program y comprobar el arranque real con base temporal para detectar omisiones del host de prueba.
- **WebApplicationFactory.** Facilitaría arrancar el punto de entrada y sustituir servicios en memoria. Requeriría referenciar Microsoft.AspNetCore.Mvc.Testing compatible con .NET 10, ausente del proyecto de pruebas, y exponer un punto de entrada accesible. No resuelve por sí sola el aislamiento SQLite. Sin necesidad adicional demostrada, no se solicita instalación.

### Matriz propuesta · 14 escenarios parametrizables

| Caso | Preparación | Aceptación |
|---|---|---|
| U1 | Ausente, tres literales, desconocido, vacío, repetido, número, mayúscula | Selección exacta o rechazo según decisión |
| U2 | Ficha multifranja, retirada, agotada y empate de posición | Una por id, orden estable, conjunto completo, retirada ausente |
| U3 | Antes, en y después de apertura, cortes y cierre | Franja e instante siguiente exactos, sin corte posterior al cierre |
| U4 | Lunes cerrado, apertura especial, cierre especial, corte heredado y jornada corta | today correcto, semana intacta, siguiente evento efectivo |
| U5 | Reloj que avanza entre lecturas, medianoche y fin de año | Una muestra, fecha Bogotá y UTC coherentes, secuencia intacta |
| U6 | DTO con cero COP, false, desconocidos y foto opcional | Tipos, nombres, nulos y omisiones exactos |
| I1 | GET completo y por cada franja sobre SQLite con historial, borrador y retirados | 200, revisión activa, stock real, orden, sin duplicados ni campos privados en JSON anidado |
| I2 | Cerrado con agotados, selección vacía y slot inválido | 200 con fichas, 200 vacío y 400 invalid_request respectivamente |
| I3 | Sin publicación, puntero inconsistente o revisión no publicada | 503 publication_unavailable sin rescatar versiones anteriores |
| I4 | Stock ausente fuera del filtro, ficha inválida, semana incompleta o foto inválida | 503 íntegro, sin resultado parcial ni datos internos |
| I5 | Base ausente, inaccesible o timeout y posterior recuperación | 503 genérico sin crear base, luego 200 sin reinicio |
| I6 | Sin sesión, cookie inválida o vigente, protección privada indisponible | Mismo menú con reloj fijo, sin Set-Cookie, redirección, CSRF ni consultas de identidad |
| I7 | Publicación concurrente con cambio de fichas, horario, stock y secuencia | Primera respuesta íntegramente A, siguiente íntegramente B |
| I8 | Lote concurrente sobre dos productos conservando revisión | Ambos estados antiguos con n o ambos nuevos con n+1, nunca mezcla |

**Prueba decisiva I7/I8.** Dos conexiones independientes al mismo archivo WAL temporal. Con barrera de interceptor antes de la segunda consulta, una vez materializado SiteState, suspender el lector. Confirmar el cambio sintético completo en la otra conexión y solo entonces liberar la lectura. Exigir que el escritor confirme antes de reanudar, con espera acotada y liberación garantizada. Comparar el JSON completo con dos resultados esperados independientes a reloj fijo. Repetir antes de cargar disponibilidad. Sin pausas arbitrarias ni endpoints de escritura. Esto verifica el lector bajo commits atómicos, no la atomicidad de futuros escritores.

### Archivos y subtareas propuestas

Único cambio de esta evaluación en `docs/SPRINT-08.md`. Previsión de 10 archivos de código y pruebas, nombres nuevos orientativos.

1. Lectura y horario en `Backend/Data/RevisionMapping.cs`, `Backend/Data/PublicMenuReader.cs`, `Backend/Data/SqliteStorage.cs` y `Backend/Features/Scheduling/BusinessSchedule.cs`. Acotar el modo de apertura al lector.
2. Contrato y registro en `Backend/Features/Catalog/PublicMenuDto.cs`, `Backend/Features/Catalog/PublicMenuEndpoints.cs` y `Backend/Program.cs`.
3. Matriz en `Backend.Tests/Catalog/PublicMenuTests.cs`, `Backend.Tests/Catalog/PublicMenuHost.cs` y `Backend.Tests/Catalog/PublicMenuIntegrationTests.cs`. Ejecutar regresión backend y registrar evidencias tras autorización.

### Registro de riesgos · seguimiento

Numeración asignada según el orden temático del contexto de continuidad. Solo SEG-56 se aborda directamente en esta evaluación. Registrar los demás no autoriza trabajo adicional.

| ID | Riesgo | Control pendiente y evidencia esperada |
|---|---|---|
| SEG-52 | Publicar contenido distinto del revisado o exponer borradores | Vincular confirmación a versión revisada, validar publicación y confirmar puntero, altas y secuencia juntos. Probar fallo intermedio |
| SEG-53 | Sobrescritura concurrente o permiso revocado antes del commit | Verificar versiones y autorización vigente dentro de la transacción según SEG-30. Probar carreras y rechazo sin efectos |
| SEG-54 | Reiniciar existencias o aplicar cambios parciales a retirados | Preservar Availability por producto, validar elegibilidad y versiones del lote completo. Probar restauración y cambio de día |
| SEG-55 | Reintento duplicado o reutilización de operationId con otra intención | Vincular autor, operación y contenido al resultado atómico. Probar respuesta perdida y conflicto |
| SEG-56 | Mezclar revisión, secuencia, horario o stock de distintos commits | Mitigado localmente en el lector mediante ARQ-03, I3–I5 e I7/I8. Pendiente comprobar atomicidad con futuros escritores reales |
| SEG-57 | Reversión de lote que pisa cambios posteriores | Comprobar versiones posteriores y elegibilidad de todos antes de revertir. Probar conflicto sin reversión parcial |
| SEG-58 | Purga que rompe referencias activas, historial o reintentos | Aplicar ARQ-06 tras ratificar plazos. Verificar referencias, operaciones en curso y recuperación antes de purgar |

## Implementación y validación local

**Alcance.** GET /api/menu. Las decisiones de filtros, categorías, Kestrel y no-store quedaron aprobadas. Se conserva la evaluación como antecedente. No se habilitaron escrituras comerciales ni se inició otra tarea.

### Cambios efectivos

- [Program](../Backend/Program.cs), [endpoint](../Backend/Features/Catalog/PublicMenuEndpoints.cs) y [DTO](../Backend/Features/Catalog/PublicMenuDto.cs). Ruta anónima con filtros estrictos, respuestas sin caché y proyección explícita. Se resuelve el contexto tras validar el filtro y dentro del manejo de errores para cubrir rutas de base inválidas.
- [Lector](../Backend/Data/PublicMenuReader.cs), [mapeo](../Backend/Data/RevisionMapping.cs) y [horario](../Backend/Features/Scheduling/BusinessSchedule.cs). La conexión del contexto de la petición se abre en modo ReadOnly antes de iniciar la transacción diferida. Esto evita crear una base ausente sin modificar SqliteStorage para los demás consumidores. El lector asocia EF a esa transacción y consume una sola muestra de TimeProvider. Se materializan todos los arrays y DTO antes del commit.
- [Unitarias](../Backend.Tests/Catalog/PublicMenuTests.cs), [host temporal](../Backend.Tests/Catalog/PublicMenuHost.cs), [integración](../Backend.Tests/Catalog/PublicMenuIntegrationTests.cs) y [host HTTPS existente](../Backend.Tests/Authentication/AuthenticationHost.cs). Se reutilizó este último para verificar una cookie realmente emitida tras login sintético. Se conservan las pruebas anteriores.
- [Contrato](API-CONTRACTS.md#lectura-pública), [DTO](API-DTO.md#lectura-pública) y este documento. Total de 6 archivos de backend, 4 de pruebas y 3 de documentación.

### Evidencia por escenario

Los 14 escenarios de la matriz se ejecutaron en 32 casos xUnit. Los parámetros distinguen fronteras de tiempo, inconsistencias y puntos de intercalado sin ampliar el alcance funcional.

| Escenarios | Evidencia local |
|---|---|
| U1, U2, U6 | Literales y ausencia de filtro, orden editorial, agotado multifranja, retirado, campos opcionales, cero, false y null. El empate de posición se verifica en I1 con inserción inversa. |
| U3–U5 | Doce instantes alrededor de apertura, cortes y cierre. Excepciones, semana habitual, jornada corta y cambio de año. Reloj que cruza el corte en una segunda llamada, con una única lectura observada en SQLite. |
| I1, I2 | Comparación del JSON completo con una expectativa independiente. Publicación activa frente a historial y borrador, foto, datos privados ausentes, selección vacía, cierre semanal, categorías, filtros y errores. |
| I3–I5 | Sin publicación, puntero a borrador, stock ausente, precio nulo, semana incompleta y foto sin validar. Ruta relativa inválida, archivo ausente sin recreación y recuperación sin reinicio. SQLITE_BUSY tras timeout simulado por interceptor, sin medir el tiempo real de espera. |
| I6 | HTTP con protección no disponible y cookie inválida, HTTPS con sesión vigente. Sin Set-Cookie ni lecturas de identidad en la consulta pública. |
| I7, I8 | Cuatro combinaciones correctas de dos cambios y dos puntos de pausa. Ver SEG-56. |

### SEG-56

Kestrel y SQLite reales en archivo temporal WAL con conexiones privadas independientes. El interceptor suspendió el lector antes de consultar Revisions o Availabilities. El escritor confirmó con el lector suspendido en los cuatro casos, sin esperar a liberar la lectura. Las barreras usan TaskCompletionSource y límites de seguridad, sin retardos arbitrarios.

- I7 cambió el puntero, la ficha, el horario y dos disponibilidades. La respuesta en curso conservó A, secuencia 7 y jornada abierta. La posterior mostró B, secuencia 8 y cierre excepcional.
- I8 conservó A y cambió dos estados opuestos. La primera respuesta mantuvo ambos valores anteriores con 7. La siguiente devolvió ambos nuevos con 8.
- Se comparó el JSON íntegro de ambas lecturas con reloj fijo. Esta evidencia demuestra aislamiento del lector frente a commits atómicos sintéticos. No certifica futuras operaciones de escritura. Los otros seis riesgos permanecen abiertos.

### Comprobaciones

- Release desde dependencias existentes, sin errores ni advertencias. La primera verificación de formato señaló dos separaciones en un inicializador de prueba. Tras corregirlas, dotnet format whitespace --verify-no-changes --no-restore correcto en ambos proyectos.
- Pruebas específicas de PublicMenu en Release, 32/32 correctas. Las pruebas de inconsistencias usan EnsureCreated en bases temporales sin los triggers de las migraciones para poder representar estados inválidos. El host HTTPS existente utiliza su esquema de prueba habitual. No se alteraron migraciones ni bases reales.
- Arranque del ejecutable Release en Testing con ruta temporal ausente y sin claves administrativas. Health 200, consulta pública 503 y filtro vacío 400, ambas respuestas de menu sin caché. Sesión privada 503. El archivo ausente no se creó.
- Frontend sin modificaciones de fuentes. ESLint, TypeScript y Vite correctos. Vitest 41/41 y Playwright Chromium 120/120 en cuatro anchos. Estas pruebas conservan la regresión del cliente actual. La conexión de React a la API queda fuera de T01.
- Regresión completa local con dotnet test Backend.Tests -c Release --no-build, 367/367 xUnit sin omisiones. Total de 528/528 al incluir Vitest y Playwright, 496 previas y 32 nuevas. Sin dependencias nuevas ni cambios de Git.
- Pendientes CI remota, Linux, entorno operativo y validación con futuros escritores comerciales. No se realizaron pruebas contra datos reales ni se implementó el servicio de derivados de fotos previsto para S10.

**Estado final.** S8-T01 implementada y validada localmente. Detenida a la espera de aprobación técnica.
