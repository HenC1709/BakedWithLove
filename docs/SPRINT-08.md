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

Numeración asignada según el orden temático del contexto de continuidad. Seguimiento consolidado en T06-D. La evidencia sintética no sustituye las pruebas por escritor.

| ID | Riesgo | Control pendiente y evidencia esperada |
|---|---|---|
| SEG-30 | Escritura o divulgación tras revocación | Abierto. T06-C aportó ocho combinaciones sintéticas. T02-B incorpora [evidencia para crear y descartar](#s8-t02-b--ciclo-de-vida-del-borrador) con ambos órdenes y cuatro revocaciones. T02-C aporta [36 casos de los tres escritores de edición](#s8-t02-c--edición-de-productos-y-horarios). T02-D verifica la [recuperación HTTP](#s8-t02-d--recuperación-y-consolidación) frente a cuatro revocaciones en ambos órdenes. T03-A verifica permiso edit y rechazo de sesiones ya revocadas en la consulta. T03-B comprueba publish y sesión revocada en el journal. T03-C acredita doce combinaciones HTTPS de publicación y revocación, incluida la recuperación concurrente con la repetición. T03-D verifica cuatro revocaciones en ambos órdenes durante la vista previa. T04-A verifica autenticación, edit y antiforgery de visibilidad. T04-B verifica cuatro formas de revocación en cinco órdenes de escritura, repetición y recuperación de visibilidad. T05-A verifica la revalidación de la sesión antes de leer disponibilidad y el vencimiento durante la lectura. T05-B comprueba retirada de availability antes de reservar la escritura y vencimiento tras guardar. T05-C comprueba revocación antes de repetir una compensación, aislamiento por autor y vencimiento tras guardar. Sigue abierto globalmente. T05-D acredita 40 combinaciones de revocación en los dos escritores, incluidas repetición y recuperación. T07-A comprueba retirada de publish antes de la revalidación y vencimiento durante la consulta del historial. T07-B comprueba revalidación tras retirar publish, vencimiento tras guardar y ambos permisos para repetir y recuperar. T07-C completa ambos órdenes para cinco revocaciones y comprueba vencimiento en repetición y recuperación. Sigue abierto globalmente. |
| SEG-52 | Publicar contenido distinto del revisado o exponer borradores | T01 excluye borradores. T06-C compara borrador y base revisada. T03-A verifica contenido, diferencias y versiones en la misma lectura. T03-B verifica sellado, punteros, altas, secuencia y recibo en una sola confirmación interna. T03-C coteja identidad, secuencia y producto en GET /api/menu tras dos publicaciones. T03-D verifica ambos órdenes de edición y publicación, rechazo de la versión obsoleta y correspondencia desde la vista previa hasta el catálogo. T04-B verifica el retiro frente a la publicación en ambos órdenes y la reaparición solo al volver a publicar. T07-A excluye borrador y publicación vigente del historial en una instantánea que cruza el commit editorial. T07-C cruza historial, vista previa y catálogo con la publicación restaurada. |
| SEG-53 | Sobrescritura o divulgación de un resultado tras revocación | T06-C comprobó ambos órdenes frente a cuatro revocaciones y conflictos de versiones entre dispositivos. T02-C verifica edit, ambos órdenes de revocación y la exclusión entre productos y horario. T02-D comprueba el permiso original y el aislamiento por autor en el GET comercial. T03-C verifica aislamiento entre publicadores y denegación del recibo al retirar publish. T04-B comprueba aislamiento por autor, permiso edit y vencimiento tras el guardado de visibilidad. SEG-30 sigue abierto. El caso de retroceso del reloj quedó reproducido y corregido en D. T07-C verifica la protección de ambos accesos al resultado de draft.restore durante la revocación. |
| SEG-54 | Reiniciar existencias o aplicar cambios parciales a retirados | T02-C conserva existencias y visibilidad, y rechaza stock operativo en el DTO. T03-B preserva estado y StockVersion de productos publicados y materializa solo altas. T04-A verifica que retirar y reincorporar en borrador conserva estado, StockVersion y Sequence. T04-B conserva el agotado en versión 2 tras dos publicaciones y excluye el alta retirada sin materializar existencias. T05-A comprueba la elegibilidad en la consulta antes y después de publicar el retiro y la reincorporación. T05-B rechaza el lote completo ante cualquier conflicto o redundancia y conserva la separación del borrador. T05-D verifica retiro y reincorporación con el estado y la versión del último lote confirmado. T07-B conserva disponibilidades y versiones hasta la publicación explícita del borrador restaurado y después. T07-C verifica lotes y compensaciones frente a la restauración y su publicación. T08 verifica el agotado confirmado al cruzar la medianoche de Bogotá. |
| SEG-55 | Reintento duplicado, cambio de intención o reutilización de clave vencida | T06-B/C verificaron respuesta perdida, equivalencia, incompatibilidad y marcas. Repetir tras cambios posteriores conservó el resultado sin avanzar sequence. La confirmación anticipada quedó impedida dentro del delegado en D. T02-C verifica repetición por escritor y conflictos si cambia la intención o el recurso. T02-D coteja los cinco resultados originales, repetidos y recuperados después de descartar y recrear. T03-B repite el recibo de publicación tras abrir otro borrador y rechaza una intención nueva sin cambios. T03-C compara ambos recibos por HTTPS tras cambiar la publicación y verifica el vencimiento a siete días. T03-D verifica dos solicitudes simultáneas con la misma clave o claves distintas. Solo se guarda una publicación. T04-B coteja un único recibo concurrente de visibilidad y su recuperación tras edición, descarte o publicación. Comprueba el vencimiento y la marca permanente. T05-B verifica equivalencia al reordenar, recuperación tras otro lote, clave incompatible y retención del historial al vencer el recibo. T05-C verifica recuperación de la compensación tras publicar y rechazo de su clave vencida antes y después de limpiar. T05-D reproduce una única confirmación por clave equivalente y rechaza la misma clave entre lote y compensación en ambos órdenes. T07-C contrasta claves concurrentes entre fuentes y modalidades de creación. |
| SEG-56 | Mezclar revisión, secuencia, horario o stock de distintos commits | Lector validado en T01. En T06-C efecto sintético, registro y sequence se confirmaron o revirtieron juntos. T02-C acredita la integración de sus tres escritores, el rollback y la secuencia pública intacta. T02-D verifica que una operación revertida no devuelve recibo y que la lectura no altera la base. T03-A verifica la lectura de una versión completa mientras otro dispositivo modifica una ficha. T03-B comprueba cuatro puntos de interrupción y la vista de otra conexión antes del commit. T03-C comprueba por HTTPS la reversión ante vencimiento de sesión y fallo previo al commit. T03-D confirma que el lector público conserva su instantánea al cruzar el commit real del escritor y que una consulta nueva refleja el cambio completo. T04-B comprueba el estado anterior desde otra conexión y la reversión de ficha, versión y recibo por fallo de E/S o vencimiento. T05-A verifica una lectura administrativa de disponibilidad que cruza la confirmación editorial. T05-B comprueba la correspondencia entre lote y catálogo y el rollback conjunto de stock, versiones, secuencia, auditoría y recibo. T05-C comprueba la compensación en ambas consultas y el rollback de los dos productos, sus versiones y los registros comerciales. T05-D cruza ambas consultas con la confirmación de un lote masivo y su compensación. T07-C coteja la revisión restaurada y las existencias tras ambos órdenes de confirmación. |
| SEG-57 | Reversión de lote que pisa cambios posteriores | T06-A exige reversión directa única y T06-C compara revisión, visibilidad y versiones resultantes. T05-C verifica compensación íntegra, versiones exactas y rechazo de incoherencias detectables. T05-D comprueba exclusión entre cambio y compensación, doble reversión y publicación concurrente. Persiste el [límite tras limpieza](MODELO-DATOS.md#L234). |
| SEG-58 | Pérdida prematura de referencias o crecimiento acumulativo | ARQ-06 conserva marcas y lotes. T06-C verificó límites por pasada, contención y recuperación posterior. T02-D acredita el límite de siete días y la marca tras limpiar un descarte real en SQLite temporal. Pendientes en S11 capacidad, recuperación de copias y conciliación de marcas perdidas o recuperadas. |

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

**Estado final.** S8-T01 aprobada técnicamente en local con 528/528.

## S8-T06-A · Persistencia y migración aditiva

Evaluación transversal aprobada. Se autorizó exclusivamente la persistencia. Base local de 528 pruebas en `c4b71f8`. La definición física, la retención y el procedimiento de recuperación están en [MODELO-DATOS](MODELO-DATOS.md#persistencia-comercial-de-s8-t06-a) y [ARQ-06](MODELO-DATOS.md#arq-06--retención-y-eliminación).

### Inspección previa y alcance

Antes de aplicar cambios en bases temporales se inspeccionaron Up, Down, el diferencial del snapshot y los dos scripts generados por dotnet ef migrations script entre AddAdministrativeSessions y AddCommercialOperations. La cuarta migración `20261221011527_AddCommercialOperations` crea tres tablas, seis FK sin cascada, diez CHECK y siete índices explícitos. Los scripts solo modifican además la entrada correspondiente del historial EF. Sin reconstrucción, DDL de triggers ni alteración de las tres migraciones anteriores. Down elimina las tres tablas en orden inverso y destruye sus datos, incluidas marcas vencidas. Requiere respaldo y recuperación probada antes de cualquier uso operativo.

**Archivos afectados (18).** Seis en Backend/Data, con BakedWithLoveDbContext, Entities/CommercialRows, Configurations/CommercialConfiguration, migración, Designer y snapshot. Diez en Backend.Tests/Data, con CommercialMigrationTests, CommercialConstraintTests, CatalogSchema, MigrationTests, IdentityMigrationIntegrity, IdentityMigrationTests, AdministrativeSessionMigrationTests, AdministrativeSessionCleanupTests, SqliteBackupTests y StorageReadinessTests. Dos documentos, MODELO-DATOS y SPRINT-08.

### Evidencia física local

| Comprobación | Resultado en SQLite temporal |
|---|---|
| Instalación limpia y evolución | Cuatro migraciones. En 3 → 4 → 3 → 4 se conservaron datos de catálogo, Identity y sesiones, SQL y páginas raíz de objetos previos. Tras Down la reaplicación dejó las tablas comerciales vacías. |
| Integridad | 18 tablas de aplicación, 23 FK, 22 índices explícitos y 20 triggers con definiciones verificadas. Se ejercitaron las protecciones históricas. integrity_check devolvió ok y foreign_key_check no devolvió filas. |
| Fallos controlados | Interrupciones antes de crear StockChanges y antes de registrar la cuarta migración. En Down, antes de eliminar Operations y antes de retirar el registro EF. Tras reabrir se compararon filas, esquema e historial completos con el estado anterior. |
| Restricciones | Clave por autor, GUID canónico, tipos, versión, huella de 32 bytes, 200/201 con objeto JSON, 204 sin cuerpo, marca al vencer y rechazo anticipado. Se comprobaron FK, unicidad de lote, reversión directa, secuencia y versión por producto. |
| Compatibilidad | Readiness rechazó la tercera versión y columnas o tablas comerciales ausentes. ProvisioningDatabase rechazó la tercera y la pérdida del índice único de reversión, y aceptó el esquema completo. Ambas validaciones ya derivan sus requisitos del modelo. |

[Pruebas físicas](../Backend.Tests/Data/CommercialMigrationTests.cs) y [restricciones](../Backend.Tests/Data/CommercialConstraintTests.cs). La primera ejecución focalizada dio 40/41. Al borrar el producto publicado, RESTRICT del catálogo devolvió 1811 antes de poder aislar la FK nueva. Se utilizó otro producto vinculado únicamente a StockChanges y se conservó la exigencia de 787. La repetición dio 41/41. Sin cambios a las protecciones de producción.

### Límites y riesgos

SEG-30 permanece abierto. SEG-53 incluye divulgación de resultados después de revocación, SEG-55 incluye reutilización de claves vencidas y SEG-58 incluye crecimiento acumulativo. La unicidad de la reversión directa aporta una restricción parcial para SEG-57. No se ha probado la lógica de reversión comercial. No se añadieron identificadores de riesgo.

Las restricciones relacionan tiempos declarados, sin ejecutar purga ni comprobar la hora real. Las marcas y el historial se conservan sin límite automático. Quedan fuera los endpoints, normalización y cálculo de huellas, recuperación idempotente, autorización transaccional y escrituras comerciales. Sin validación sobre bases reales, CI remota, Linux ni ensayo de restauración operativa.

### Resultado de la regresión

Release sin errores ni advertencias. Verificación de formato de ambos proyectos correcta. EF Core 10.0.16 sin cambios de modelo pendientes. Diferencias entre modelos comprobadas por etapa, incluida la correspondencia del cuarto modelo con el snapshot actual.

**540/540 locales.** 379 xUnit sin omisiones, 41 Vitest y 120 Playwright Chromium. Se conservaron las 528 pruebas anteriores y se añadieron 12 casos de persistencia y readiness. ESLint, TypeScript y Vite correctos.

**Estado.** S8-T06-A aprobada técnicamente en local con 540/540.

## S8-T06-B · Normalización, huellas y recuperación idempotente

**Alcance autorizado.** Infraestructura interna sobre la cuarta migración existente. La línea base de 540 incluye los cambios locales de T06-A que ya estaban en el árbol al iniciar. No se agregó ninguna ruta al ejecutable. Se registraron el servicio por petición y la limpieza acotada. Las rutas de comando sintético y recuperación solo se mapearon en Kestrel de pruebas. SEG-30 permanece abierto.

### Contrato de integración

1. El servidor determina el tipo estable y el recurso canónico. El adaptador de cada comando deberá construir OperationRequest con el identificador de operación separado y el DTO validado completo, incluidas todas las versiones esperadas, identificadores de base y referencias que condicionen el cambio. La clave de búsqueda es (autor autenticado, operationId). No tomar el autor o el permiso del cuerpo.
2. [OperationFingerprint](../Backend/Features/Operations/OperationFingerprint.cs) calcula SHA-256 de una matriz JSON UTF-8 sin sangría con versión, tipo, recurso y contenido. V1 ordena las propiedades por nombre ordinal y conserva textos, mayúsculas, espacios internos, null explícito y orden de arrays. Únicamente ordena product.slots en altas y reemplazos, e items por productId en availability.batch. No elimina duplicados. Rechaza propiedades repetidas, claves repetidas en esos conjuntos y números que no sean enteros Int64 exactos. La validación de negocio de cada DTO queda fuera de este componente.
3. Para cambiar la normalización, incorporar otra versión, mantener la rama V1 mientras queden resultados V1 recuperables y cambiar el valor para altas nuevas. Un reintento siempre usa la versión almacenada. Ante una versión desconocida, devolver 409 sin ejecutar la modificación. Un vector fijo comprueba compatibilidad de la representación y del hash. No se almacena el documento normalizado.
4. [OperationJournal](../Backend/Features/Operations/OperationJournal.cs) usa desde la corrección de T06-D un contexto nuevo en un ámbito privado. El propio servicio abre una transacción de escritura inmediata y autoriza antes de consultar el registro. La búsqueda precede a la evaluación de versiones comerciales. Una coincidencia vigente devuelve el estado y cuerpo originales. Otro tipo, huella incompatible o clave vencida generan 409 operation_conflict. Un reintento equivalente no vuelve a ejecutar el delegado.
5. El delegado devuelve el resultado y las altas pendientes. El servicio aplica las altas con su contexto privado. [OperationSuccess](../Backend/Features/Operations/OperationSuccess.cs) construye solo resultados tipados de éxito con campos de salida. Para 204 almacena NULL y reproduce una respuesta sin cuerpo. OperationJournal confirma antes de devolver el éxito y dispone la transacción sin confirmar al fallar. Ante confirmación incierta, consultar el resultado con la misma identidad antes de reconciliar. Un fallo de almacenamiento no equivale a un conflicto.
6. La recuperación selecciona por autor e identificador, vuelve a comprobar el ticket mediante EditorialSessionValidator y exige el permiso del tipo almacenado. Editar, publicar y modificar disponibilidad exigen permisos independientes. Sin sesión válida se rechaza con 401, sin permiso con 403, y si la clave falta, pertenece a otro autor o venció con 404. Un éxito se presenta como operationId, status y result, que vale null para 204. La reproducción del comando conserva el estado original. Ver [contrato](API-DTO.md#disponibilidad-independiente).
7. El vencimiento usa TimeProvider con la precisión UTC en segundos del esquema. ConfirmedAtUtc se toma al guardar el éxito dentro de la transacción. ExpiresAtUtc está a 604800 segundos de esa marca. El código no depende del momento de limpieza para negar acceso. Ver [ARQ-06](MODELO-DATOS.md#arq-06--retención-y-eliminación) para el límite de filas, la periodicidad y el coste acumulado.

### Archivos afectados en T06-B

Doce archivos. Cinco de backend, cuatro en Backend/Features/Operations y el registro en [Program](../Backend/Program.cs). Cinco de pruebas, [host HTTPS compartido](../Backend.Tests/Authentication/AuthenticationHost.cs), [host de operaciones](../Backend.Tests/Operations/OperationJournalHost.cs), [normalización](../Backend.Tests/Operations/OperationFingerprintTests.cs), [registro](../Backend.Tests/Operations/OperationJournalTests.cs) y [recuperación](../Backend.Tests/Operations/OperationRecoveryTests.cs). Dos documentos, MODELO-DATOS y SPRINT-08.

### Validación local

| Grupo | Evidencia |
|---|---|
| Normalización | Siete casos con vector SHA-256 V1, escapes, orden de campos y conjuntos, galerías e hitos ordenados, recursos y versiones distintas, nulos y entradas ambiguas. |
| Concurrencia | Dos peticiones HTTPS con contextos independientes sobre SQLite WAL temporal. Una barrera detuvo la primera antes del commit y un interceptor confirmó el intento de transacción de la segunda. Mismo contenido produjo dos respuestas idénticas y un efecto. Contenido incompatible produjo un éxito y un 409 con un efecto. |
| Commit y rollback | Kestrel abortó la conexión después del commit. Consulta y repetición recuperaron el resultado original sin duplicar el efecto. Se revirtió después de guardar ambas filas y se forzó además un error de inserción con un trigger exclusivo de prueba. En ambos casos quedaron cero filas. El reintento posterior funcionó. |
| Privacidad y acceso | Dos autores con la misma clave conservaron respuestas separadas. Se rechazaron usuario anónimo, sesión revocada, nueva sesión sin permiso original y tipo desconocido. Se comprobó que el texto privado del comando no figuraba en el resultado. |
| Caducidad | Resultado disponible un tick antes del límite y 404 al alcanzarlo. Reutilización rechazada con 409 antes y después de la limpieza. Se conservaron claves sin cuerpo, estado ni huella. Para 101 resultados vencidos y uno vigente las pasadas retiraron 100, 1 y 0, preservando el vigente. |

**Límites.** Se probaron comandos sintéticos con Identity, cookies HTTPS, antiforgery y SQLite reales en entorno temporal. La programación periódica usa el servicio alojado. Las pruebas invocaron pasadas con reloj controlado sin esperar un día real. No se ha verificado la capacidad en producción ni se han integrado escritores reales, autorización transaccional definitiva, carreras con revocación administrativa o exposición de la ruta privada en producción. No se iniciaron T06-C ni T06-D. CI remota, Linux y validación operativa pendientes.

**Resultado.** 17/17 pruebas específicas y 557/557 en regresión local, incluidas las 540 previas. Release con 396 xUnit sin omisiones, 41 Vitest y 120 Playwright Chromium. Compilación sin advertencias ni errores, ESLint, TypeScript y Vite correctos. Se corrigió una sangría del host sintético y se verificó el formato de ambos proyectos. Tras ajustar la periodicidad diaria se repitieron las 396 pruebas de backend con éxito.

**Estado.** T06-B aprobada técnicamente en local con 557/557.

## S8-T06-C · Autorización transaccional y versiones

**Alcance.** Exclusivamente infraestructura compartida y efectos sintéticos. Base local de 557 pruebas con T06-A y T06-B presentes en el árbol de trabajo. Las rutas de pruebas solo existen en Kestrel temporal. No se modificaron Program, contratos, esquema ni migraciones en esta fase.

### Orden de ejecución

1. El middleware privado de S7 valida transporte, protección, cookie y antiforgery según corresponda. [OperationJournal](../Backend/Features/Operations/OperationJournal.cs) crea su contexto en un ámbito privado. Abre la transacción inmediata de SQLite mediante EF antes de consultar estado de la operación. El resultado histórico también se recupera dentro de la reserva.
2. [EditorialSessionValidator](../Backend/Features/Authentication/EditorialSessionValidator.cs) comparte el contexto de la petición y vuelve a leer identidad, activación, sello, sesión persistente, propietario, creación, revocación, vencimiento y permisos. Se comprueba el permiso específico del tipo de comando. Una sesión inviable produce 401 y se retira la cookie obsoleta. Un permiso insuficiente en una sesión vigente produce 403.
3. Se consulta la clave del autor y se exige el permiso original antes de revelar un resultado. Una repetición equivalente devuelve el éxito histórico aunque hayan avanzado las versiones. El registro vencido o incompatible impide la reutilización. La ausencia de registro da paso a las precondiciones del comando nuevo.
4. [OperationVersions](../Backend/Features/Operations/OperationVersions.cs) compara el identificador y versión del borrador activo, la base revisada contra borrador y publicación, o la revisión pública y versiones de todos los productos incluidos. Para deshacer lee las versiones resultantes del lote indicado por el recurso. Los conflictos de borrador, revisión y existencias se distinguen con 409. El último informa los identificadores en conflicto. Las claves repetidas o lotes vacíos son 422. El adaptador futuro debe entregar el DTO validado y el identificador del lote en formato GUID D para deshacer.
5. Solo un comando nuevo y válido llega al delegado. El servicio guarda efecto y registro dentro de la misma transacción. Comprueba el incremento real de sequence frente al previsto para cambios públicos y revalida el tiempo del ticket antes del commit. Los errores de almacenamiento y contención agotada devuelven 503 sin éxito ni eliminación de cookie. Una confirmación incierta requiere conciliación con la misma clave.

### SEG-30 · Evidencia sintética, abierto

[Pruebas de autorización concurrente](../Backend.Tests/Operations/OperationAuthorizationTests.cs) con Kestrel HTTPS, Identity, SQLite temporal WAL, conexiones independientes, interceptores de transacción y barreras con espera acotada. Cada orden se ejecutó con revocación individual de la sesión, retirada del permiso de disponibilidad, desactivación y cambio exclusivo del sello.

- **Revocación primero.** Se detuvieron tres solicitudes ya autenticadas antes de adquirir la reserva. Tras confirmar la revocación, el comando nuevo, la repetición y la recuperación devolvieron 401 sin contenido histórico. Permanecieron el único efecto y registro iniciales, con secuencia 8.
- **Escritura primero.** Se detuvo la confirmación tras guardar efecto, registro y secuencia. La conexión revocadora intentó adquirir la escritura y quedó pendiente. Al liberar la primera, el comando confirmó 201, la revocación terminó y se rechazaron las consultas y repeticiones posteriores. Quedaron un efecto, una operación y un avance de 7 a 8.
- El vencimiento mientras se espera la transacción también rechazó la escritura. La sesión nueva sin permiso de T06-B mantuvo el 403. Estas pruebas no cierran SEG-30. Cada futura escritura comercial deberá demostrar ambos órdenes y sus propios efectos, permisos y versiones.

### Validaciones complementarias

| Grupo | Evidencia local |
|---|---|
| Reserva SQLite | Una segunda conexión intentó BEGIN IMMEDIATE tras la apertura de la primera y antes de su primera consulta. Recibió SQLITE_BUSY 5. En el orden contrario se agotó la espera, se obtuvo 503 y al liberar la reserva el reintento confirmó una vez. |
| Versiones y reintentos | Dos sesiones independientes. Una versión obsoleta impidió todo el lote. Tras avanzar a 9, la repetición devolvió la respuesta de 8 sin duplicar el incremento. Se probaron borrador, revisión base, publicación, retirados, duplicados y versiones de deshacer. |
| Rollback | Fallos al insertar el registro, al cambiar la secuencia y antes de confirmar. Se verificó con otro contexto la ausencia de efectos y registros nuevos y la conservación de la secuencia. Reintento tras recuperar el almacenamiento. |
| Limpieza | 101 vencidos y un vigente produjeron pasadas de 100, 1 y 0. Con escritor activo la limpieza cedió y se recuperó después. Reloj monotónico simulado antes de reservar, antes de actualizar y después de actualizar. Se comprobó que el lote no quedara aplicado al agotar el presupuesto. |

**Archivos de esta fase (12).** Backend con OperationJournal, OperationVersions y [OperationCleanup](../Backend/Features/Operations/OperationCleanup.cs). Pruebas con el [host](../Backend.Tests/Operations/OperationJournalHost.cs), OperationJournalTests, OperationRecoveryTests, OperationAuthorizationTests, [OperationVersionTests](../Backend.Tests/Operations/OperationVersionTests.cs) y [OperationStorageTests](../Backend.Tests/Operations/OperationStorageTests.cs). Documentación en ARQUITECTURA, MODELO-DATOS y SPRINT-08.

**Límites.** Las escrituras de prueba agregan filas a SyntheticEffects y usan metadatos sintéticos de secuencia e idempotencia. Los cambios de versiones y el historial para probar deshacer son preparaciones de datos. No se publicaron revisiones ni se implementaron modificaciones comerciales. El límite de limpieza es cooperativo, como se detalla en ARQ-06. No se ejecutaron CI remota, Linux, bases reales ni validaciones de producción.

**Resultado.** 37/37 pruebas específicas. Regresión local 577/577 con las 557 previas y 20 nuevas. Release 416 xUnit sin omisiones, 41 Vitest y 120 Playwright Chromium. Se corrigieron el ámbito de una declaración using y la sangría de una prueba nueva. Compilación final sin advertencias ni errores, formato de ambos proyectos, ESLint, TypeScript, Vite y git diff --check correctos.

**Estado.** T06-C aprobada técnicamente en local con 577/577.

## S8-T06-D · Consolidación técnica local

**Dictamen.** Revisión y regresión concluidas sobre HEAD c4b71f8 y los cambios locales de T06-A/B/C. La aceptación de las garantías compartidas queda condicionada a los dos hallazgos siguientes. T06 y SEG-30 permanecen abiertos. T02 no se inició. La consolidación inicial de D solo cambió documentación. Tras su aprobación se autorizaron las dos correcciones que se detallan al final de esta sección.

### Hallazgos de la revisión transversal

1. **Control de la confirmación, SEG-30, SEG-55 y SEG-56.** [OperationJournal](../Backend/Features/Operations/OperationJournal.cs#L107) entrega al delegado el DbContext completo. Comprueba la identidad de la transacción después de ejecutarlo. Si un delegado confirma antes de regresar, el control llega demasiado tarde para revertir sus efectos y podrían faltar el registro y el incremento. Además, un futuro endpoint podría solicitar directamente el contexto. No hay escritores comerciales registrados en producción. La revisión estática no permite asegurar que sea imposible saltarse el servicio. Solicitar autorización para proteger la propiedad del commit y probar que un intento de confirmación prematura deja cero efectos. Exigir revisión de cada ruta futura según [ARQ-02](ARQUITECTURA.md#integración-obligatoria-de-escritores-comerciales-de-s8).
2. **Permiso de recuperación y reloj, SEG-53.** En [RunAsync](../Backend/Features/Operations/OperationJournal.cs#L58) la comprobación del permiso original depende de que la fila no haya vencido. En la rama de recuperación se evalúa de nuevo la caducidad al decidir si entregar el cuerpo. Si la primera lectura detecta vencimiento y el reloj UTC retrocede antes de la segunda, una fila todavía sin limpiar podría entregarse al autor sin el permiso original. Requiere sesión vigente y un salto de reloj en esa ventana. La ruta no está habilitada en producción. Solicitar autorización para hacer definitiva la decisión de vencimiento y exigir siempre el permiso antes de devolver contenido. Validar con reloj controlado y autor sin permiso.

En la revisión inicial, ambos hallazgos procedían de inspección de código. La reproducción y la corrección autorizadas después se describen al final de esta sección. Los casos de regresión existentes prueban los caminos ordinarios y las carreras documentadas en C.

### Integración y revisión del diff

- A mantiene el esquema de cuatro migraciones. Las entidades y configuraciones de las tres tablas corresponden al snapshot y al modelo de destino. EF no detectó cambios pendientes. La regresión conserva la comparación explícita entre las etapas tercera y cuarta, así como las pruebas físicas de reversión y rollback.
- B y C utilizan el mismo contenido para la huella y las precondiciones. La revalidación transaccional precede al registro del autor. La repetición válida precede a las versiones actuales. El incremento previsto se contrasta con el valor real antes del commit ordinario. Ver [secuencia y retención](MODELO-DATOS.md#arq-06--retención-y-eliminación).
- Se revisaron cambios seguidos por Git y archivos nuevos, incluidos pruebas, Designer y migración. El chequeo de duplicados de items se solapa entre normalización y versiones para distinguir el 422 del formato inválido y detectar GUID equivalentes. No se eliminó código. Las ramas previstas para futuros comandos aún no tienen consumidores comerciales.
- Program registra servicios, limpieza, sondas, carta pública y sesión. El mapeo de comandos sintéticos, recuperación y sondeos administrativos pertenece al anfitrión de pruebas. No se hallaron registros de producción ni cambios en el frontend, dependencias o las primeras tres migraciones.

### Validación de cierre

| Verificación | Evidencia local |
|---|---|
| Regresión | 577/577 existentes. Release 416 xUnit sin omisiones, 41 Vitest y 120 Playwright Chromium. Sin pruebas nuevas. |
| Estática y compilación | Release sin errores ni advertencias. Formato de ambos proyectos, ESLint, TypeScript, Vite y git diff --check correctos. |
| SQLite | Se aplicaron únicamente las cuatro migraciones existentes en un archivo temporal nuevo. integrity_check ok, foreign_key_check vacío, 20 triggers y SiteState inicial. Lectura independiente mediante node:sqlite. |
| Ejecutable Release en Testing | Health 200. Readiness 503 con volumen de fotos incompleto y 200 sin reiniciar tras preparar sus cuatro carpetas. Menu 503 esperado al no haber publicación. |
| Exposición HTTP | GET de recuperación, POST sintético y GET de prueba de permiso devolvieron 404. Rutas contrastadas también en el código de arranque. |

**Operación pendiente en S11.** CI remota y Linux sin verificar en esta fase. Mantener pendientes validaciones de identidad, claves, proxy, acceso restringido, capacidad, crecimiento de marcas y lotes y ensayo de respaldo y recuperación. Ver [limitaciones de restauración y Down](MODELO-DATOS.md#persistencia-comercial-de-s8-t06-a). La reaplicación de la cuarta migración no recupera el historial perdido.

### Inventario pendiente de confirmar

**Modificados (17)**

- [Backend.Tests/Authentication/AuthenticationHost.cs](../Backend.Tests/Authentication/AuthenticationHost.cs)
- [Backend.Tests/Data/AdministrativeSessionCleanupTests.cs](../Backend.Tests/Data/AdministrativeSessionCleanupTests.cs)
- [Backend.Tests/Data/AdministrativeSessionMigrationTests.cs](../Backend.Tests/Data/AdministrativeSessionMigrationTests.cs)
- [Backend.Tests/Data/CatalogSchema.cs](../Backend.Tests/Data/CatalogSchema.cs)
- [Backend.Tests/Data/IdentityMigrationIntegrity.cs](../Backend.Tests/Data/IdentityMigrationIntegrity.cs)
- [Backend.Tests/Data/IdentityMigrationTests.cs](../Backend.Tests/Data/IdentityMigrationTests.cs)
- [Backend.Tests/Data/MigrationTests.cs](../Backend.Tests/Data/MigrationTests.cs)
- [Backend.Tests/Data/SqliteBackupTests.cs](../Backend.Tests/Data/SqliteBackupTests.cs)
- [Backend.Tests/Data/StorageReadinessTests.cs](../Backend.Tests/Data/StorageReadinessTests.cs)
- [Backend/Data/BakedWithLoveDbContext.cs](../Backend/Data/BakedWithLoveDbContext.cs)
- [Backend/Data/Migrations/BakedWithLoveDbContextModelSnapshot.cs](../Backend/Data/Migrations/BakedWithLoveDbContextModelSnapshot.cs)
- [Backend/Program.cs](../Backend/Program.cs)
- [docs/API-CONTRACTS.md](../docs/API-CONTRACTS.md)
- [docs/API-DTO.md](../docs/API-DTO.md)
- [docs/ARQUITECTURA.md](../docs/ARQUITECTURA.md)
- [docs/MODELO-DATOS.md](../docs/MODELO-DATOS.md)
- [docs/SPRINT-08.md](../docs/SPRINT-08.md)

**Nuevos sin seguimiento (19)**

- [Backend.Tests/Data/CommercialConstraintTests.cs](../Backend.Tests/Data/CommercialConstraintTests.cs)
- [Backend.Tests/Data/CommercialMigrationTests.cs](../Backend.Tests/Data/CommercialMigrationTests.cs)
- [Backend.Tests/Operations/OperationAuthorizationTests.cs](../Backend.Tests/Operations/OperationAuthorizationTests.cs)
- [Backend.Tests/Operations/OperationBoundaryTests.cs](../Backend.Tests/Operations/OperationBoundaryTests.cs)
- [Backend.Tests/Operations/OperationFingerprintTests.cs](../Backend.Tests/Operations/OperationFingerprintTests.cs)
- [Backend.Tests/Operations/OperationJournalHost.cs](../Backend.Tests/Operations/OperationJournalHost.cs)
- [Backend.Tests/Operations/OperationJournalTests.cs](../Backend.Tests/Operations/OperationJournalTests.cs)
- [Backend.Tests/Operations/OperationRecoveryTests.cs](../Backend.Tests/Operations/OperationRecoveryTests.cs)
- [Backend.Tests/Operations/OperationStorageTests.cs](../Backend.Tests/Operations/OperationStorageTests.cs)
- [Backend.Tests/Operations/OperationVersionTests.cs](../Backend.Tests/Operations/OperationVersionTests.cs)
- [Backend/Data/Configurations/CommercialConfiguration.cs](../Backend/Data/Configurations/CommercialConfiguration.cs)
- [Backend/Data/Entities/CommercialRows.cs](../Backend/Data/Entities/CommercialRows.cs)
- [Backend/Data/Migrations/20261221011527_AddCommercialOperations.Designer.cs](../Backend/Data/Migrations/20261221011527_AddCommercialOperations.Designer.cs)
- [Backend/Data/Migrations/20261221011527_AddCommercialOperations.cs](../Backend/Data/Migrations/20261221011527_AddCommercialOperations.cs)
- [Backend/Features/Operations/OperationCleanup.cs](../Backend/Features/Operations/OperationCleanup.cs)
- [Backend/Features/Operations/OperationFingerprint.cs](../Backend/Features/Operations/OperationFingerprint.cs)
- [Backend/Features/Operations/OperationJournal.cs](../Backend/Features/Operations/OperationJournal.cs)
- [Backend/Features/Operations/OperationSuccess.cs](../Backend/Features/Operations/OperationSuccess.cs)
- [Backend/Features/Operations/OperationVersions.cs](../Backend/Features/Operations/OperationVersions.cs)
Sin cambios en el índice. Stash 78ceefb preservado.

### Correcciones autorizadas de T06-D

- **Propiedad de la transacción.** En la versión anterior, la prueba interrumpió el comando sintético tras una confirmación anticipada. La respuesta fue 503, pero otra conexión encontró un efecto persistido con cero recibos. La nueva firma omite el contexto y la transacción. OperationJournal y EditorialSessionValidator resuelven el mismo contexto dentro de un ámbito privado. El contexto que un delegado obtenga del ámbito HTTP pertenece a otro ámbito. El delegado entrega altas pendientes y un resultado. El journal aplica y guarda las altas, añade el recibo y avanza la secuencia en una única transacción bajo su control. La prueba corregida verifica cero efectos y recibos, secuencia 7 y un solo avance a 8 tras reintentar.
- **Vencimiento y permiso.** La versión anterior evaluaba dos veces el vencimiento de un mismo recibo. El reloj de prueba marcó el límite exacto y luego volvió un tick. La respuesta incluyó datos históricos pese a que el autor carecía del permiso original. Ahora una sola muestra decide la vigencia dentro de la transacción. Si el recibo es vigente, se exige su permiso antes de preparar el resultado. Continúan la comprobación de autor, sesión y vencimiento del ticket. Se probaron retroceso, avance, límite exacto y el caso vigente con y sin permiso.
- [Regresión específica](../Backend.Tests/Operations/OperationBoundaryTests.cs) en Kestrel HTTPS y SQLite físico temporal. Antes de corregir, 6 de 7 casos fallaron. Después, 7 de 7 correctos. Los casos existentes de rollback cubren fallos al guardar el recibo, cambiar la secuencia y confirmar. El efecto sintético se genera en SQLite al insertar el producto de prueba, dentro de la transacción, sin alterar el esquema de producción. Se ajustó la inyección del fallo para abortar al guardar la segunda parte con independencia del orden de inserción de EF.
- El contrato de cambios del delegado cubre las altas necesarias para los ensayos. Las capacidades de lectura y modificación adicionales se definirán al autorizar los escritores que las necesiten. El control del journal se aplica a sus propios comandos. Verificar por escritor que las rutas comerciales lo utilicen. SEG-30 sigue abierto y las verificaciones operativas de S11 siguen pendientes.

**Resultado final.** 584/584 pruebas locales. Se conservaron las 577 anteriores y se añadieron siete casos. Release sin errores ni advertencias, formato correcto en ambos proyectos, 423 xUnit sin omisiones, 41 Vitest, 120 Playwright Chromium, ESLint, TypeScript y Vite correctos. Modelo EF sin cambios pendientes. En una base nueva temporal, las cuatro migraciones existentes conservaron 20 triggers. integrity_check devolvió ok y foreign_key_check no encontró filas. La repetición completa de xUnit pasó tras ajustar la inyección del fallo de la prueba preexistente.

**Estado.** T06-D aprobado definitivamente por el Tech Lead con ambos hallazgos corregidos. HEAD verificado al comenzar T02-A, `1ada996`. SEG-30 permanece abierto.

## S8-T02 · Evaluación aprobada

1. T02 cubre productos y horarios. El cambio de visibilidad corresponde a T04, la restauración a T07 y la galería y el sitio a S10.
2. Sin publicación previa, el primer borrador parte de una carta vacía, DraftVersion 0 y BusinessSchedule.Regular(). Cuando hay publicación se conserva su horario y contenido.
3. GET /api/admin/operations/{id} autorizado para T02-D, con autor y permiso original vigentes. Habilitado en dicha fase.
4. [API-DTO](API-DTO.md#L57) omite gallery y site hasta S10.

División aprobada. T02-A aprobado técnicamente en local con 594/594. Autorización posterior exclusiva para T02-B. T02-B comprende el ciclo de vida privado, T02-C la edición y validación y T02-D la recuperación y validación integral. La estimación inicial de 32 escenarios corresponde a la tarea completa.

### T02-A · Integración transaccional

La firma de T06-D permitía describir altas pero carecía de lectura consistente y cambios sobre claves existentes. La sobrecarga de [OperationJournal](../Backend/Features/Operations/OperationJournal.cs) comparte autorización, resolución idempotente, [precondiciones](../Backend/Features/Operations/OperationVersions.cs), persistencia y confirmación. El delegado anterior conserva sus dos parámetros y limita las altas sintéticas a Product en lugar de object. La [decisión de borrador](../Backend/Features/Operations/OperationJournal.Drafts.cs) se toma en memoria después de la reserva y sin acceso a EF. Se admite una sola decisión por operación. Una repetición resuelta no vuelve a invocar al delegado.

El journal carga una revisión por su puntero, comprueba coherencia, entrega copias y conserva privadamente las filas rastreadas. Los rechazos vuelven sin guardar ni consumir la clave. [RevisionMapping](../Backend/Data/RevisionMapping.cs) comparte la conversión de ficha a fila. Se conservan sus lectores previos y se usan consultas asíncronas en la nueva ruta. La actualización conserva posición y visibilidad, calcula diferencias por franja y usa las claves de día o fecha de la revisión para el horario. [MenuDraft.NextVersion](../Backend/Features/Publishing/MenuDraft.cs) concentra el incremento comprobado. El descarte desvincula el puntero y elimina la revisión privada con sus dependientes. EF ordena ambos cambios en el mismo guardado. No se eliminan identidades compartidas.

No hay escritor HTTP comercial ni implementación de los DTO de entrada. La selección del horario inicial por el futuro escritor, la correspondencia entre DTO, huella y decisión y la validación completa por campo siguen pendientes. Contratos actualizados en [API-CONTRACTS](API-CONTRACTS.md#L114), [API-DTO](API-DTO.md#L56) y [ARQ-02](ARQUITECTURA.md#integración-obligatoria-de-escritores-comerciales-de-s8).

### Matriz de validación de T02-A

[Diez casos nuevos](../Backend.Tests/Operations/DraftTransactionTests.cs) sobre el [host sintético](../Backend.Tests/Operations/OperationJournalHost.cs). Un caso de firma y nueve casos de integración con Kestrel HTTPS, Identity, datos sintéticos y SQLite físico temporal.

| Garantía | Casos | Evidencia buscada |
|---|---:|---|
| Límite del delegado y reserva | 2 | Firma restringida y lectura conjunta de versión, ficha y cortes confirmados por otra conexión justo antes de adquirir la reserva. |
| Altas e historial | 2 | Autor del ticket, recibo único y repetición. Descarte y nueva copia desde la publicación sin pérdida de productos, fotos ni semana histórica. |
| Versión única y claves compuestas | 1 | Ediciones consecutivas de ficha y horario, conflicto obsoleto, alta, modificación y baja de excepciones y conservación de franjas de otras revisiones. |
| Rechazos y coherencia | 3 | Rechazo con errores de campo y reutilización de clave sin crear stock, decisión incompatible o cambio de stock denegados y semana almacenada incompleta rechazada antes del delegado. |
| Atomicidad | 2 | Otra conexión conserva la vista previa al commit y tras el fallo inducido, tanto al descartar como al reemplazar. Sin recibo, avance de versión ni pérdida del puntero. |

**Incidencia de prueba.** La primera ejecución focalizada pasó 12 de 14 casos. Dos aserciones del delegado sintético localizaron una ficha por posición pese al empate intencionado y al identificador aleatorio de otra ficha. El host respondió 500. Tras seleccionar la identidad por ProductId pasaron los 14 casos, incluidos los siete de T06-D sin cambios. Se incorporaron después tres casos adicionales.

**Riesgos.** SEG-30 continúa abierto. SEG-52, SEG-53, SEG-54, SEG-55, SEG-56 y SEG-58 conservan el seguimiento del [registro](#registro-de-riesgos--seguimiento). El límite de capacidades, la conservación de referencias y el rollback tienen evidencia sintética. Falta acreditar cada escritor real, incluidos ambos órdenes de revocación y la ausencia de vías alternativas. Sin nuevos identificadores.

**Resultado local de T02-A.** 594/594, incluidas las 584 anteriores. `dotnet build Backend.Tests -c Release --no-restore` sin advertencias ni errores. `dotnet test Backend.Tests -c Release --no-build` completó 433 xUnit sin omisiones. Verificación de formato sin cambios en ambos proyectos y `git diff --check` correcto. Desde Frontend, `npm run test:unit` completó 41 Vitest, `npm run build` validó TypeScript y Vite, `npm run test:e2e -- --reporter=dot` completó 120 Playwright Chromium y `npm run lint` pasó. Sin cambios de código frontend. CI remota, Linux, infraestructura operativa y flujos comerciales reales pendientes. Sin migraciones nuevas ni uso de datos reales. Implementación local terminada, pendiente aprobación del Tech Lead.

## S8-T02-B · Ciclo de vida del borrador

**Alcance autorizado.** T02-A aprobado en local con 594/594. Sus cambios estaban en el árbol sobre HEAD `1ada996`. T02-B añade exclusivamente GET y POST /api/admin/draft y POST /api/admin/draft/discard. T02-C y T02-D siguen pendientes. No hay ruta comercial de recuperación. La recuperación en esta fase consiste en repetir el mismo comando con el mismo autor, permiso e intención.

### Integración y archivos

- [Program](../Backend/Program.cs) registra [DraftEndpoints](../Backend/Features/Publishing/DraftEndpoints.cs) bajo edit. Ambas escrituras pasan por validación antiforgery y el DTO estricto antes de ExecuteAsync. El servidor elige tipo y recurso. Para descartar, usa los mismos valores de id y versión en la huella y en las precondiciones. Para crear, usa el horario habitual únicamente sin publicación. La revisión estática de los tres manejadores no encontró contexto EF ni confirmación propia.
- [Lectura del journal](../Backend/Features/Operations/OperationJournal.ReadDraft.cs), [instantánea compartida](../Backend/Features/Operations/OperationJournal.Drafts.cs) y [DTO privado](../Backend/Features/Publishing/DraftDto.cs). Conexión de solo lectura y transacción diferida para GET. El journal conserva los límites de escritura de T02-A. Se verifica la referencia a foto validada. Orden por posición e id, franjas por código de dominio, semana por día y excepciones por fecha. La salida omite datos de almacenamiento y existencias reales.
- [Host HTTPS](../Backend.Tests/Authentication/AuthenticationHost.cs), [escenario](../Backend.Tests/Operations/OperationJournalHost.cs) y [ayuda de revocación](../Backend.Tests/Operations/OperationAuthorizationTests.cs). Las pruebas del ciclo usan los manejadores comerciales sin mapear los comandos sintéticos ni el GET de recuperación de T06. Documentación en [contratos](API-CONTRACTS.md#L114), [DTO](API-DTO.md#L56), [arquitectura](ARQUITECTURA.md#integración-obligatoria-de-escritores-comerciales-de-s8) y este sprint.

### Matriz local de T02-B

[Ciclo y DTO](../Backend.Tests/Operations/DraftLifecycleTests.cs) y [autorización y rollback](../Backend.Tests/Operations/DraftAuthorizationTests.cs). Una prueba unitaria y 32 casos de integración en Kestrel HTTPS con Identity, SQLite temporal y datos sintéticos.

| Garantía | Casos | Comprobación |
|---|---:|---|
| Representación y ciclo | 4 | DTO con precio pendiente y elección inicial. Primera carta, 404, versión obsoleta, nueva identidad, reproducción 201 y 204 después de cambios, claves incompatibles. Clonación con excepción, fotos, fichas retiradas, historial, orden y existencias. Entradas incompletas, ambiguas o de T07. |
| Concurrencia | 2 | Pausa de GET durante la lectura de franjas, descarte confirmado en otra conexión y lectura posterior 404. Dos sesiones creadoras con claves distintas y una sola revisión, un recibo y un conflicto. |
| Acceso y atomicidad | 3 | Sesión, edit y antiforgery. Fallo inyectado antes de confirmar cada escritor, comprobación mediante otro contexto y reintento de la misma clave. |
| Revocación primero | 16 | Dos escritores por cuatro revocaciones por dos situaciones independientes, intención nueva válida y repetición de éxito previo. |
| Escritor primero | 8 | Dos escritores por cuatro revocaciones con espera antes de la confirmación, posterior denegación de repetición y lectura. |

**SEG-30 abierto.** Se comprueban revocación individual, retirada de edit, desactivación y rotación del sello. Si se revoca después del middleware y antes de la reserva, se exige 401 sin revelar el resultado. Si el escritor ya tiene la reserva, el revocador debe esperar y se comprueba el único recibo con la identidad del comando, su estado, el puntero y la secuencia pública intacta. Pendientes los demás escritores y la recuperación de T02-D. Sin nuevos identificadores de riesgo.

**Incidencias.** La primera ejecución de seis casos tuvo un fallo de preparación. El auxiliar de datos intentó insertar una nueva revisión antes de descartar el borrador de muestra y SQLite rechazó la segunda DraftKey. Se ordenó la preparación para descartar primero mediante HTTP, sin alterar la restricción ni las aserciones. Pasaron los 25 casos focalizados de la siguiente ejecución. Se separaron las revocaciones de intenciones nuevas y repeticiones para evitar que un conflicto previo invalidara la intención nueva. El verificador de formato señaló dos saltos de línea en el auxiliar de envío. Se corrigieron y la verificación posterior pasó.

**Resultado local.** 627/627, las 594 previas y 33 nuevas. `dotnet build Backend.Tests -c Release --no-restore` sin errores ni advertencias y `dotnet test Backend.Tests -c Release --no-build` con 466 xUnit correctas y cero omisiones. Durante esa ejecución solo se aplicó el ajuste de espacios indicado en el auxiliar de pruebas. Formato verificado en ambos proyectos y `git diff --check` correcto. Desde Frontend, ESLint y build TypeScript/Vite correctos, 41 Vitest y 120 Playwright Chromium correctas. Sin cambios del frontend. La recuperación se probó por repetición HTTP, sin simular un corte físico de red en estas rutas. No se usaron bases reales. CI remota, Linux y operación en infraestructura final pendientes. T02-B aprobada técnicamente en local con 627/627. T02-A y B confirmadas en bee1806.

## S8-T02-C · Edición de productos y horarios

**Alcance.** El Tech Lead aprobó T02-A y T02-B en local. Inicio en feature/sprint-08-catalog-api con HEAD `bee1806`, árbol limpio y stash `78ceefb`. T02-C comprende exclusivamente las tres ediciones de borrador. Quedan fuera la publicación, los cambios de visibilidad, la restauración, las existencias operativas y la consulta de recibos por GET.

### Implementación y archivos

- [DraftEndpoints](../Backend/Features/Publishing/DraftEndpoints.cs) registra POST products, PUT products/{id} y PUT schedule bajo /api/admin/draft con edit y el middleware antiforgery vigente. [Manejadores](../Backend/Features/Publishing/DraftEndpoints.Edit.cs) interpretan el contenido de OperationRequest, validan tipos, referencias de entrada y códigos del dominio, y devuelven decisiones restringidas. Ningún manejador resuelve EF, lee el estado comercial antes de ExecuteAsync ni puede confirmar la transacción.
- [BusinessSchedule](../Backend/Features/Scheduling/BusinessSchedule.cs) identifica el campo o índice infractor en las reglas de jornada ya existentes. La validación se completa antes de preparar cambios. El journal conserva el puntero, la revisión pública y Sequence. Las asignaciones y excepciones se actualizan por clave compuesta mediante las capacidades de T02-A.
- El alta obtiene una identidad nueva y la posición posterior a la máxima. El reemplazo toma la identidad de la ruta, mantiene la posición y hereda la visibilidad de la ficha encontrada. Un precio pendiente queda como null y cero permanece como valor explícito. Las altas sin Availability requieren initialAvailability incluso al reemplazar. Una ficha publicada no puede escribir esa elección. La API solo vincula fotos previamente validadas.
- [Contratos](API-CONTRACTS.md#L117), [campos de intercambio](API-DTO.md#L22), [arquitectura](ARQUITECTURA.md#integración-obligatoria-de-escritores-comerciales-de-s8) y este sprint documentan las decisiones. Los cuatro documentos, los tres archivos de implementación y los dos archivos de pruebas suman nueve archivos.

### Matriz de validación de T02-C

[Edición y concurrencia](../Backend.Tests/Operations/DraftEditTests.cs) y [autorización y atomicidad](../Backend.Tests/Operations/DraftEditAuthorizationTests.cs). Los 48 casos nuevos incluyen una prueba unitaria de la ruta de error por corte heredado y 47 casos con Kestrel HTTPS, Identity, SQLite físico temporal y datos sintéticos.

| Garantía | Casos | Evidencia |
|---|---:|---|
| Productos y contratos | 4 | Alta tras posiciones empatadas, edición de precio y elección inicial, identidad y fotografía histórica, visibilidad conservada, referencia ajena al borrador, rechazos de importes, franjas, categorías, campos duplicados y borrador obsoleto. Corrección con la misma clave tras rechazo. |
| Horarios | 2 | Error por ruta en el dominio y en HTTP. Semana incompleta, días duplicados, horas imposibles, cortes, herencia, fechas, cierres y excepciones contradictorias. Reemplazo y eliminación de excepciones sin efectos parciales. |
| Concurrencia y atomicidad | 5 | Dos carreras entre dispositivos, con producto u horario primero. Una sola edición confirmada y un 409. Fallo inducido antes del commit en cada escritor, lectura por otro contexto, reintento y reproducción sin nuevo incremento. Cambio de intención rechazado. |
| Acceso a las rutas | 1 | Los tres escritores rechazan solicitudes sin antiforgery y sesiones nuevas sin edit aunque conserven los demás permisos. |
| Revocación concurrente | 36 | Tres escritores por cuatro revocaciones por tres situaciones. Se inspeccionan el estado persistido, el recibo, las versiones y la secuencia tras cada carrera. |

**SEG-30 abierto.** Revocación individual, retirada de edit, desactivación y rotación del sello. Con revocación confirmada antes de la reserva, 12 intenciones nuevas y 12 repeticiones recibieron 401 sin divulgar resultados ni aplicar cambios adicionales. En las otras 12 carreras el revocador esperó a la confirmación del escritor y el reintento posterior recibió 401. Quedan pendientes los escritores futuros y GET /api/admin/operations/{id}. Se mantienen los identificadores del [registro de riesgos](#registro-de-riesgos--seguimiento).

**Evidencia focalizada.** Pasaron los 40 casos de autorización, rollback y repetición y los ocho de edición, validación y concurrencia. Se comprobó la reproducción de respuestas históricas mediante HTTP, incluida una creación repetida tras editar la ficha. Se inyectaron fallos antes de confirmar. No se simuló una desconexión física de red en estas rutas.

**Regresión local.** 675/675, las 627 anteriores y 48 nuevas. `dotnet build Backend.Tests -c Release --no-restore` sin errores ni advertencias. `dotnet test Backend.Tests -c Release --no-build` con 514 xUnit sin omisiones. `dotnet format` con --verify-no-changes y --no-restore en ambos proyectos correcto. Desde Frontend pasaron lint, test:unit (41 Vitest), build (TypeScript y Vite) y test:e2e (120 Playwright Chromium). Sin cambios de código frontend. `git diff --check` sin errores, con aviso LF a CRLF para DraftEndpoints.cs. Sin fallos funcionales observados. La comprobación estática incluyó la revisión de los manejadores y de los tres archivos nuevos.

**Estado.** T02-C aprobada técnicamente en local con 675/675 y confirmada en `41de168`. Sin cambios de esquema ni dependencias. La recuperación por GET quedó reservada para T02-D.

## S8-T02-D · Recuperación y consolidación

**Alcance autorizado.** HEAD inicial `41de168`, rama `feature/sprint-08-catalog-api`, árbol limpio y stash `78ceefb`. T02-D añade únicamente GET /api/admin/operations/{id}. T02-A aporta las capacidades restringidas, T02-B el ciclo de vida y T02-C los editores. Se conservan las matrices anteriores y se añade evidencia del camino de recuperación común.

### Integración y archivos

- [Program](../Backend/Program.cs) registra [OperationEndpoints](../Backend/Features/Operations/OperationEndpoints.cs). La ruta privada exige autenticación, acepta el UUID en formato D y delega en [RecoverAsync](../Backend/Features/Operations/OperationJournal.cs). Se conserva el permiso original de cada tipo de comando. El servidor no recibe un autor alternativo ni consulta la versión actual. El GET usa la reserva transaccional aprobada para ordenar la consulta y las revocaciones. Puede esperar por el escritor activo. No ejecuta cambios, renovaciones ni limpieza.
- [AuthenticationHost](../Backend.Tests/Authentication/AuthenticationHost.cs) y [OperationJournalHost](../Backend.Tests/Operations/OperationJournalHost.cs) usan la misma ruta que la aplicación. El reloj de las operaciones se inyecta en el host de prueba, manteniendo las comprobaciones de vencimiento exacto de T06-D. Se eliminó el mapeo duplicado que antes solo existía en las pruebas.
- [DraftLifecycleTests](../Backend.Tests/Operations/DraftLifecycleTests.cs) comprobaba el 404 previo a habilitar la ruta. Ahora compara el recibo histórico y conserva el 404 con una clave desconocida. [OperationRecoveryTests](../Backend.Tests/Operations/OperationRecoveryTests.cs) comprueba los dos resultados distintos obtenidos por autores con la misma clave. Los comandos de ese caso son sintéticos y se consultan mediante el GET comercial.
- [DraftRecoveryTests](../Backend.Tests/Operations/DraftRecoveryTests.cs) incorpora las pruebas siguientes. Actualizados [API-CONTRACTS](API-CONTRACTS.md#L131), [API-DTO](API-DTO.md#L62), [ARQUITECTURA](ARQUITECTURA.md#integración-obligatoria-de-escritores-comerciales-de-s8) y este sprint. Once archivos en total.

### Correspondencia de los cinco escritores

Una misma prueba encadena las cinco escrituras sobre una publicación sintética, descarta el borrador y crea otro. Dos días después según el reloj de operaciones, compara cada estado y cuerpo original con la repetición y con el GET. Cada GET responde 200 con exactamente operationId, status y result.

| Comando | Estado original y repetido | Resultado histórico |
|---|---:|---|
| POST draft | 201 | Identidad del borrador anterior, versión 0 y base publicada |
| POST draft/products | 201 | Identidad de la ficha nueva, borrador y versión 1 |
| PUT draft/products/{id} | 200 | Borrador y versión 2 |
| PUT draft/schedule | 200 | Borrador y versión 3 |
| POST draft/discard | 204 | Repetición sin cuerpo y result nulo en GET |

Una conexión independiente abierta durante todo el bloque obtiene el mismo PRAGMA data_version antes y después de las cinco consultas y repeticiones. Se verifican los siete recibos esperados, el único borrador nuevo en versión 0, la misma publicación, Sequence 7 y las existencias operativas. Esta evidencia cubre ausencia de cambios confirmados en SQLite. El análisis del flujo de RecoverAsync confirma que el método retorna antes de preparar la escritura.

### Matriz adicional de T02-D

| Garantía | Casos nuevos | Evidencia |
|---|---:|---|
| Correspondencia histórica | 1 | Secuencia de cinco escritores descrita arriba con Kestrel HTTPS e Identity. |
| Autorización concurrente | 8 | Revocación individual, retirada de edit, desactivación y rotación del sello en ambos órdenes. Si la revocación gana, 401 sin resultado. Si la reserva del GET gana, la revocación espera y la siguiente consulta recibe 401. Una sesión nueva sin edit recibe 403. |
| Atomicidad y retención | 2 | GET concurrente con fallo antes de confirmar espera y recibe 404. Misma clave recuperable tras reintento confirmado. Descarte recuperable hasta un tick antes del séptimo día, 404 en el límite y después de limpiar, marca conservada y 409 al reutilizarla. |
| Identificadores inválidos | 2 | Formato inválido y UUID vacío reciben 400 invalid_request. |
| Recibo incompleto | 1 | Prueba unitaria de rechazo de un 201 almacenado sin resultado. |

**Límites.** SEG-30 permanece abierto para los demás escritores. La recuperación de T02 está verificada en HTTP local con datos sintéticos y archivos SQLite temporales. Se simularon el tiempo y el fallo anterior a la confirmación. La prueba de respuesta perdida de T06 utiliza un comando sintético. No se cortó físicamente la red ni la alimentación durante los comandos comerciales. La recuperación desde respaldo, conciliación de marcas, CI remota, Linux y entorno operativo siguen pendientes. No se inició S8-T03.

**Resultado local.** 689/689, las 675 anteriores y 14 nuevas. Los dos grupos focalizados pasaron con 18 y 14 casos respectivamente. Tras reforzar el aislamiento entre autores, `dotnet build Backend.Tests -c Release --no-restore` completó sin errores ni advertencias y `dotnet test Backend.Tests -c Release --no-build` pasó con 528 xUnit sin omisiones. Verificación de formato en ambos proyectos correcta. En Frontend pasaron lint, test:unit (41 Vitest), build TypeScript/Vite y test:e2e (120 Playwright Chromium). Revisión estática de las rutas y del diff sin errores. Git avisó de la futura conversión LF a CRLF en DraftLifecycleTests.cs. Sin incidencias funcionales ni desviaciones de alcance. El Tech Lead aprobó definitivamente T02 en su totalidad con 689/689. Cierre local confirmado en 35261eb.

## S8-T03 · Decisiones aprobadas

La evaluación técnica quedó aprobada. T03-A cubre la vista previa y las diferencias. T03-B queda reservada para la capacidad transaccional de publicación y sellado, T03-C para el endpoint comercial con autorización e idempotencia y T03-D para la consolidación, concurrencia y regresión. Tras aprobar T03-A se autorizó exclusivamente T03-B.

1. Rechazar al publicar una carta completamente vacía.
2. Rechazar al publicar una revisión sin diferencias editoriales.
3. Registrar como autor de la revisión publicada al usuario que confirme la publicación.
4. Mantener el contrato vigente sin comprobante obligatorio de consulta de vista previa.
5. Reservar el historial de publicaciones para T07.

### T03-A · Vista previa consistente y diferencias

**Alcance.** Rama feature/sprint-08-catalog-api, HEAD inicial 35261eb, árbol limpio y stash 78ceefb. Se habilita únicamente GET /api/admin/draft/preview. Las condiciones de publicación anteriores quedan documentadas. Esta lectura permite revisar una carta vacía, una copia sin cambios o un producto con precio pendiente. No decide ni ejecuta la publicación.

**Implementación y archivos.** [DraftEndpoints](../Backend/Features/Publishing/DraftEndpoints.cs) aplica la política edit del grupo. [OperationJournal.ReadDraft](../Backend/Features/Operations/OperationJournal.ReadDraft.cs) revalida la sesión y reconstruye borrador y base en una transacción SQLite de solo lectura. [DraftDto](../Backend/Features/Publishing/DraftDto.cs) comparte su proyección con [la comparación](../Backend/Features/Publishing/DraftDto.Preview.cs). Se conserva la salida de GET draft. La vista previa aporta únicamente changes. Los campos omitidos se comparan por su representación editorial y las franjas por sus valores en orden canónico. Horarios y fichas se relacionan por claves estables. El estado de stock y su versión quedan fuera.

[Contrato](API-CONTRACTS.md#L125), [DTO](API-DTO.md#L61), [arquitectura](ARQUITECTURA.md#integración-obligatoria-de-escritores-comerciales-de-s8) y este sprint documentan el alcance. El contrato establece rutas y valores anterior y nuevo. Se concretaron como path, oldValue y newValue. En la primera revisión el horario es nuevo incluso con la lista de productos vacía. La ausencia de diferencias frente a una base se representa con changes vacío.

### Validación de T03-A

[Comparación unitaria](../Backend.Tests/Publishing/DraftComparisonTests.cs) y [consulta HTTP](../Backend.Tests/Operations/DraftPreviewTests.cs). Once casos adicionales. Las integraciones usan Kestrel HTTPS, Identity, SQLite físico temporal y datos sintéticos.

| Garantía | Casos | Comprobación |
|---|---:|---|
| Comparación editorial | 3 | Igualdad por valor sin metadatos, inserción frente a reordenación, eliminación de excepciones y retorno a un corte heredado. |
| Primera revisión y borrador incompleto | 1 | Sin borrador 404. Borrador vacío 200. Alta con precio null y elección inicial soldOut sin crear Availability. |
| Revisión con base | 2 | Copia sin diferencias aun después de un cambio operativo sintético. PRAGMA data_version estable en otra conexión, punteros, secuencia, versiones y recibos intactos. Ediciones de ficha, semana, cortes y excepciones con resultados repetibles. |
| Edición concurrente | 1 | Pausa antes de leer franjas y confirmación de un PUT desde otra sesión. La consulta iniciada conserva la respuesta anterior completa y la siguiente refleja la versión nueva y sus diferencias. |
| Acceso | 4 | Consulta anónima, revocación individual, retirada de edit, desactivación y cambio del sello. 401 tras la revocación y 403 en sesión nueva sin edit. |

**Incidencias de entorno.** El primer intento aislado falló en los ocho casos HTTP al negociar TLS con Windows. Los 120 casos de Playwright no pudieron lanzar Chromium desde el entorno aislado. Se cerraron los dos servidores Vite de ese intento y se repitieron las validaciones en el entorno local con los recursos existentes. Pasaron los ocho casos focalizados y los 120 de Chromium sin instalar componentes, cambiar confianza de certificados ni relajar controles.

**Riesgos y límites.** SEG-30 continúa abierto globalmente. SEG-52 y SEG-56 incorporan evidencia de lectura. Se probó revocación anterior a la solicitud y edición concurrente con la consulta. No se ensayó una revocación en mitad de la lectura. Sin cambios en triggers, esquema ni dependencias. Sellado, escritura de publicaciones y comprobación final de elegibilidad pendientes de autorización. CI remota, Linux y operación real pendientes.

**Resultado local.** 700/700, las 689 anteriores y 11 nuevas. Compilación Release de Backend.Tests con --no-restore sin errores ni advertencias. `dotnet test Backend.Tests -c Release --no-build` completó 539 xUnit sin omisiones. Formato de ambos proyectos verificado con dotnet format --verify-no-changes --no-restore. En Frontend pasaron lint, test:unit (41 Vitest), build TypeScript/Vite y test:e2e (120 Playwright Chromium). Sin cambios del frontend. `git diff --check` sin errores, con avisos de conversión LF a CRLF en tres archivos C#. Diez archivos afectados. Sin desviaciones del alcance. T03-A aprobada técnicamente con observación. Se reserva para T03-D la revocación concurrente durante una lectura de vista previa.

### T03-B · Capacidad restringida de publicación y sellado

**Alcance.** Inicio en feature/sprint-08-catalog-api con HEAD `3c28ce8`, árbol limpio y stash `78ceefb`. Publicación interna sin registrar POST /api/admin/publications. El contexto privado, la conexión, la transacción y la confirmación permanecen en [OperationJournal](../Backend/Features/Operations/OperationJournal.cs). [PublishAsync](../Backend/Features/Operations/OperationJournal.Publication.cs) recibe los datos revisados y la sesión. Rechaza la vía alternativa de delegados para publication.create.

**Preparación.** El journal autoriza publish bajo reserva y resuelve la clave y la huella antes de consultar las versiones de una intención nueva. OperationVersions compara id, DraftVersion y base con la publicación vigente. SnapshotAsync reconstruye fichas y horario mediante RevisionMapping. MenuRevision.Prepare valida las fichas incluidas y separa las disponibilidades nuevas. La proyección de T03-A compara el resultado editorial con la base, sin incorporar el estado operativo. Una carta sin fichas incluidas o sin cambios se rechaza internamente con 422 sin registrar éxito. Estas dos condiciones aún no tienen un código de error HTTP específico acordado. Su presentación por la futura ruta queda para T03-C.

**Persistencia.** Se comprobaron los tres guardados del [modelo](MODELO-DATOS.md#L183) con la misma instancia de contexto y una transacción activa. Primero se materializan las altas, se limpia la disponibilidad inicial y se desvincula el borrador. Después se sella la revisión con el autor del ticket y la hora UTC. El tercer guardado cambia el puntero público y registra el resultado previsto. Se incrementa Sequence exactamente una vez, se comprueba su valor y se vuelve a comprobar el vencimiento antes de confirmar. Se conserva la identidad de la revisión y la versión revisada. Ver [arquitectura](ARQUITECTURA.md#integración-obligatoria-de-escritores-comerciales-de-s8).

**Pruebas y archivos.** [OperationJournalHost](../Backend.Tests/Operations/OperationJournalHost.cs) observa los guardados. [OperationVersionTests](../Backend.Tests/Operations/OperationVersionTests.cs) conserva las comprobaciones de versiones y reemplaza el segundo efecto artificial por el sellado real, con dos recibos, un efecto sintético de edición y el puntero publicado. [PublicationTests](../Backend.Tests/Operations/PublicationTests.cs) y [PublicationPersistenceTests](../Backend.Tests/Operations/PublicationPersistenceTests.cs) añaden once casos. Nueve archivos afectados incluyendo este sprint, arquitectura y modelo.

| Garantía | Nuevos | Evidencia |
|---|---:|---|
| Interfaz restringida | 1 | Firma interna sin delegado, contexto EF, conexión ni transacción como argumentos. |
| Primera publicación | 1 | Identidad, versión, autor distinto del creador, foto, franjas, precio cero, agotado visible, recibo idéntico, conflicto por cambio de intención e inmutabilidad física. |
| Rechazos y autorización | 4 | Carta vacía, precio pendiente, identidad, versión y base incorrectas, sesión revocada y permiso edit sin publish. Sin recibo ni avance. |
| Publicación posterior | 1 | Cambio operativo sintético después de abrir el borrador, rollback y reintento. Conservación de StockVersion, estado, publicación anterior, historial y fotos. Solo una disponibilidad nueva. Copia sin diferencias rechazada y operación original recuperable. |
| Rollback | 4 | Fallo tras cada guardado y antes del commit con Sequence ya incrementada. Otra conexión sigue viendo el borrador y ningún alta ni recibo. Tras revertir se recuperan punteros, versión, autor y elección inicial. La misma clave admite un único reintento confirmado. |

**Entorno y límites.** Identity y autenticación local con datos sintéticos, SQLite físico temporal, cuatro migraciones aplicadas, veinte triggers guard_* presentes y comprobación de claves foráneas sin filas. SQLite rechazó modificar la revisión y eliminar una ficha sellada con el código extendido 1811. El servicio se invoca directamente con un contexto privado de prueba. No se expone el escritor HTTP ni se valida su antiforgery en esta etapa. Los fallos son inyectados y no equivalen a cortes físicos. SEG-30 sigue abierto. T03-C, T03-D, CI remota, Linux y validaciones operativas pendientes.

**Incidencias.** La primera ejecución de seis casos obtuvo 401 al faltar ruta y metadatos de endpoint privado en el contexto de prueba. Se reprodujo el contexto administrativo en memoria conservando el filtro de cookies. Pasaron cinco casos. La comprobación de inmutabilidad recibió SQLITE_READONLY (8) porque compartía conexión con el lector público. Se separaron las conexiones y se exigió el rechazo específico del trigger. Pasaron los 12 casos focalizados, incluidos los once nuevos y el caso migrado. Después de ampliar la verificación de rollback en una publicación posterior se repitieron con 12/12. La advertencia temporal de campo de prueba sin asignar desapareció al incorporar las pruebas de interrupción. Se corrigió el formato de una consulta LINQ y de un inicializador de prueba.

**Resultado local.** 711/711, las 700 anteriores y 11 nuevas. Compilación Release de Backend.Tests con --no-restore sin errores ni advertencias. `dotnet test Backend.Tests -c Release --no-build` completó 550/550 xUnit en 8 min 11 s, sin omisiones. Formato verificado en Backend y Backend.Tests con dotnet format --verify-no-changes --no-restore. En Frontend pasaron ESLint, 41/41 Vitest, compilación TypeScript/Vite y 120/120 Playwright Chromium. `git diff --check` sin errores, con aviso de conversión LF a CRLF en OperationVersionTests.cs. Sin desviaciones de alcance, cambios de esquema, dependencias ni frontend. T03-B aprobada técnicamente en local con 711/711.

### T03-C · Endpoint comercial, autorización e idempotencia

**Alcance.** Inicio en feature/sprint-08-catalog-api con HEAD `94c7317`, árbol limpio y stash `78ceefb`. [DraftEndpoints](../Backend/Features/Publishing/DraftEndpoints.cs) registra POST /api/admin/publications con publish, sin requerir edit ni consulta previa de vista previa. La entrada comparte las opciones estrictas del borrador. [OperationJournal.Publication](../Backend/Features/Operations/OperationJournal.Publication.cs) conserva los tres guardados de T03-B y la confirmación común. Se completó ProblemDetails para los dos rechazos del conjunto de la revisión. El código invalid_publication permite distinguirlos de una ficha inválida incluso cuando todos los productos son válidos. El título identifica si faltan productos incluidos o cambios editoriales. No cambian los estados HTTP.

**Contrato.** [API-CONTRACTS](API-CONTRACTS.md#L126), [API-DTO](API-DTO.md#L61) y [arquitectura](ARQUITECTURA.md#L59) documentan la entrada, errores y recuperación. La primera publicación exige baseRevisionId explícitamente null. La repetición equivalente devuelve el 201 original aunque ya no exista el borrador o haya cambiado la revisión pública. La consulta del autor con publish devuelve 200 con operationId, status y result. Una intención incompatible devuelve 409 operation_conflict. No se amplía la retención.

**Validación focalizada.** [PublicationHttpTests](../Backend.Tests/Operations/PublicationHttpTests.cs) y [PublicationHttpAuthorizationTests](../Backend.Tests/Operations/PublicationHttpAuthorizationTests.cs) incorporan 19 casos de integración HTTPS en Kestrel con Identity sintético y SQLite físico temporal. Se comprobaron cuatro migraciones aplicadas, veinte triggers guard_* y ausencia de violaciones de claves foráneas. Ocho archivos afectados, incluidos los cuatro documentos.

| Garantía | Casos | Evidencia |
|---|---:|---|
| Ciclo y recuperación | 1 | Dos publicaciones sin vista previa, modificación intermedia por HTTP, 422 sin cambios, dos respuestas 201 y cotejo de repeticiones y consultas. Clave incompatible y vencida. Dos lecturas públicas muestran el producto agotado, nombre, identidad y secuencia esperados. Autor, StockVersion, recibos y punteros comprobados en SQLite. |
| Entrada, precondiciones y reglas | 3 | JSON inválido, incompleto, duplicado, desconocido o mal tipado en el transporte, GUID vacíos y versión negativa. Conflictos de identidad, versión y base. Carta vacía y precio pendiente. Sin alta, sellado, recibo ni avance ante rechazo. |
| Acceso y confidencialidad | 1 | 401 sin sesión con token anónimo, 400 sin token o con token ajeno, publicación con publish sin edit, 404 para otro publicador y 403 al repetir o recuperar con sesión nueva sin publish. |
| Fallos antes de confirmar | 2 | Vencimiento simulado tras guardar el recibo devuelve 401. Fallo de E/S inyectado devuelve 503 authentication_unavailable, consulta 404 y reintento satisfactorio. Se comprueba rollback de los efectos en ambos casos. |
| Revocación | 12 | Sesión, permiso, desactivación y sello de seguridad. Si la revocación confirma primero, se deniega con 401 tanto una intención nueva como una repetición y su GET concurrente. Si el escritor tiene la reserva primero, la revocación espera, se confirma una vez y se deniegan los accesos posteriores. |

**Incidencias.** El entorno aislado impidió negociar HTTPS con SSPI y localizar Chromium. Las pruebas se repitieron localmente fuera de ese aislamiento, sin cambios de certificados ni instalaciones. El primer reintento de Playwright encontró ocupado el puerto 4173. Se identificaron y cerraron los dos servidores Vite de la ejecución anterior. En la primera ejecución con HTTPS funcional pasaron 18 de 19 casos. El auxiliar RequestToken esperaba Set-Cookie al volver a pedir un token para una sesión con cookie antiforgery vigente. La prueba utiliza ahora la cabecera ya emitida en la otra sesión. La repetición focalizada pasó 19/19.

**Límites.** SEG-30 permanece abierto. T03-D conserva la consolidación integral y la revocación concurrente durante una lectura de vista previa. No se simularon cortes físicos ni se ejecutaron CI remota, Linux o pruebas sobre infraestructura real.

**Resultado local.** 730/730, las 711 anteriores y 19 nuevas. Compilación Release de Backend.Tests con --no-restore sin errores ni advertencias. `dotnet test Backend.Tests -c Release --no-build` completó 569/569 xUnit en 4 min 41 s, sin omisiones. Formato de Backend y Backend.Tests verificado mediante dotnet format --no-restore --verify-no-changes. Pasaron ESLint, Vitest 41/41, compilación TypeScript/Vite y Playwright Chromium 120/120. `git diff --check` sin errores, con avisos LF a CRLF en los dos archivos de producción. Sin cambios de frontend, esquema, triggers o dependencias. Sin desviaciones de alcance. T03-C aprobada técnicamente en local con 730/730.

### T03-D · Consolidación de publicación editorial

**Alcance.** Inicio en feature/sprint-08-catalog-api con HEAD `dd64714`, árbol limpio y stash `78ceefb`. Se añadieron 13 casos HTTPS con Kestrel, Identity sintético y SQLite físico temporal. [OperationJournalHost](../Backend.Tests/Operations/OperationJournalHost.cs) conecta la barrera de lectura con el interceptor de pruebas. Solo detiene una consulta transaccional. Se sincronizan la ejecución de comandos, el inicio de transacción y la confirmación. Los límites de espera detectan bloqueos, sin retardos para imponer el orden. Sin cambios del motor, contrato o esquema.

| Comprobación adicional | Casos | Resultado observado |
|---|---:|---|
| [Vista previa y revocación](../Backend.Tests/Operations/PublicationConcurrencyTests.cs) | 8 | Sesión individual, retirada de edit, desactivación y sello de seguridad. La revocación confirma con la petición aún en curso en los dos órdenes descritos abajo. |
| Edición de horario y publicación | 2 | Dos sesiones tras una vista previa. Si confirma primero la edición, la versión revisada queda obsoleta y el POST devuelve 409 draft_conflict sin recibo. Si confirma primero la publicación, la edición devuelve 409 y se conserva el horario revisado. |
| Dos solicitudes de publicación | 2 | La segunda llega a la reserva mientras la primera espera para confirmar. Claves distintas producen 201 y 409 draft_conflict. La misma clave produce dos respuestas 201 idénticas. Solo un recibo, una revisión sellada y un incremento en ambos casos. |
| [Borrador, vista previa, publicación y lectura pública](../Backend.Tests/Operations/PublicationSnapshotTests.cs) | 1 | Una lectura iniciada antes de confirmar termina después con la revisión anterior. Una segunda lectura justo antes de confirmar sigue viendo los datos originales. Una consulta posterior muestra la revisión confirmada, horario, productos y disponibilidad. Se cotejan respuesta, repetición y recuperación. |

**Observación de T03-A resuelta.** Se pausa la petición después del middleware, antes de ejecutar la consulta transaccional de AdministrativeSessions. Si se confirma la revocación en ese intervalo, la revalidación responde 401 sin contenido editorial. En el otro orden, la consulta de sesión ya fijó la instantánea autorizada y se pausa la lectura de ProductSlots. La revocación confirma sin esperar al lector. El GET en curso devuelve 200 con la vista completa anterior y el siguiente recibe 401. Se mantiene la comprobación final de vencimiento. Ver [punto de autorización](ARQUITECTURA.md#L55). SEG-30 permanece abierto globalmente.

**Correspondencia editorial.** Se cotejan los campos del borrador con la vista previa y las diferencias de nombre, alta y horario. Un cambio operativo sintético posterior modifica StockVersion y lleva Sequence de 7 a 8. La vista previa permanece idéntica. Se detiene el lector después de leer SiteState y antes de consultar Revisions. Se comparan identidad, secuencia, categorías, productos con sus existencias y semana, excluyendo valores dependientes del reloj. Antes de confirmar, otra conexión tampoco ve el alta de disponibilidad, el sello ni el recibo. Después, Sequence vale 9, el producto existente sigue disponible en versión 1 y el nuevo aparece agotado en versión 0. La revisión conserva identidad, versión, base y autor. La recuperación no adelanta la secuencia.

**Evidencias reutilizadas.** [T03-B](#L485) cubre los cuatro fallos inyectados, la inmutabilidad física y el orden de los tres guardados. [T03-C](#L509) cubre los rechazos comerciales, la autoría, el permiso original, la recuperación tras otra publicación, el vencimiento y la retención. La base temporal posterior a la publicación devuelve `ok` en integrity_check, cero filas en foreign_key_check, cuatro migraciones aplicadas y veinte triggers guard_*.

**Límites.** No se observaron defectos de producción que requirieran corrección. Los cambios operativos y fallos de persistencia son sintéticos. No se probaron cortes físicos, recuperación operativa real, CI remota ni Linux.

**Resultado local.** 743/743, las 730 anteriores y 13 adicionales. La selección focalizada pasó 13/13. Compilación Release de Backend.Tests con --no-restore sin advertencias ni errores. Formato y analizadores de Backend y Backend.Tests mediante dotnet format --no-restore --verify-no-changes. `dotnet test Backend.Tests -c Release --no-build` completó 582/582 xUnit en 5 min 5 s sin omisiones. En Frontend pasaron ESLint, TypeScript, Vite, 41/41 Vitest y 120/120 Playwright Chromium. `git diff --check` sin incidencias. Cinco archivos afectados, tres de pruebas y dos de documentación. Sin desviaciones. T03-D aprobada. S8-T03 cerrada definitivamente en el ámbito técnico local con 743/743.

## S8-T04 · Retiro editorial de productos

**Evaluación aprobada.** El cambio a retired y la reincorporación con included solo afectan al borrador. Una intención nueva con versión vigente que pide la visibilidad actual se rechaza en ambas direcciones. El alta retirada antes de su primera publicación sigue editable con su elección inicial, queda fuera de la revisión preparada y se excluye de las diferencias efectivas. Se permite retirar la última ficha incluida. Publicar una carta vacía continúa prohibido. Recuperar una revisión histórica sigue reservado a T07.

### T04-A · Visibilidad y diferencias efectivas

**Alcance.** Inicio en feature/sprint-08-catalog-api con HEAD `02054ad`, árbol limpio y stash `78ceefb`. Se autorizó solo la implementación y validación funcional. [Registro de ruta](../Backend/Features/Publishing/DraftEndpoints.cs) y [entrada](../Backend/Features/Publishing/DraftEndpoints.Edit.cs) para PATCH /api/admin/draft/products/{id}/visibility. [Contrato](API-CONTRACTS.md#L119), [DTO](API-DTO.md#L59) y [arquitectura](ARQUITECTURA.md#L65). Trece archivos afectados entre cinco de producción, cuatro de pruebas y cuatro documentos.

**Escritura.** La [decisión restringida](../Backend/Features/Operations/OperationJournal.Drafts.cs) usa la clave compuesta de la ficha rastreada. Solo se asigna Visibility. StageProductAsync conserva el rechazo de cambios indirectos. Se reutilizan la autorización transaccional, la resolución de la operación previa a las precondiciones, OperationVersions, el incremento común de DraftVersion y el recibo 200. Se normalizan los GUID de producto y borrador para product.visibility sin cambiar las huellas de otros comandos. La repetición equivalente devuelve el resultado original, una reutilización incompatible devuelve 409 operation_conflict y una intención nueva redundante devuelve 422 invalid_product sin guardar cambios.

**Causa y corrección.** [ChangesFrom](../Backend/Features/Publishing/DraftDto.Preview.cs) comparaba todas las fichas administrativas aunque [Prepare](../Backend/Features/Publishing/MenuRevision.cs) omitía las altas retiradas sin existencias. Ahora comparten el criterio de conservación. Se filtran únicamente los elementos de la comparación, incluido el caso de reordenación. La vista previa mantiene la ficha en products, admite precio pendiente y no escribe. El indicador de alta procede de initialAvailability validado contra la existencia de Availability. El estado operativo y su versión quedan fuera de la comparación.

| Garantía adicional | Casos | Evidencia |
|---|---:|---|
| [Orden de las diferencias](../Backend.Tests/Publishing/DraftComparisonTests.cs) y [preparación](../Backend.Tests/Publishing/MenuRevisionTests.cs) | 2 unitarios | Se excluye el alta retirada incluso al reordenar. Una ficha nueva retirada con precio pendiente no se sella ni genera existencias, y la preparación conserva el borrador. |
| [Retiro y reincorporación](../Backend.Tests/Operations/DraftVisibilityTests.cs) | 1 HTTPS | Comparación del borrador completo, diferencias de visibilidad en ambos sentidos, catálogo público intacto, fotos y referencias en tres revisiones, existencias, versiones y secuencia. Cuatro migraciones aplicadas, veinte triggers guard_* y cero violaciones de FK. |
| Intenciones y precondiciones | 2 HTTPS | Repetición equivalente tras otra edición, claves incompatibles por producto o estado, redundancia en ambos sentidos, formato, ficha inexistente, identidad y versión obsoletas, rechazo de existencias en el formulario. |
| Acceso | 1 HTTPS | 401 con token anónimo, 400 sin antiforgery y 403 con sesión vigente sin edit. Sin recibos ni avance de secuencia. |
| [Altas retiradas y última ficha](../Backend.Tests/Operations/DraftVisibilityPreviewTests.cs) | 2 HTTPS | Alta retirada como único cambio de una copia publicada, edición posterior, lectura repetible sin escrituras observadas, reincorporación y elección inicial conservada. Publicar sin diferencias o sin fichas incluidas devuelve 422 invalid_publication. |

**Límites.** HTTPS local con Kestrel, Identity sintético y SQLite físico temporal. T04-B queda pendiente para concurrencia, revocación, recuperación, rollback e integración consolidada con publicación. Se conserva el tratamiento común de 503 sin simular fallos de este escritor en T04-A. SEG-30 sigue abierto. Sin CI remota, Linux ni validación operativa real.

**Resultado local.** 751/751, las 743 anteriores y ocho adicionales. Selección focalizada 8/8. Compilación Release de Backend.Tests con --no-restore sin advertencias ni errores. `dotnet test Backend.Tests -c Release --no-build` completó 590/590 xUnit en 4 min 56 s sin omisiones. Formato y analizadores de Backend y Backend.Tests mediante dotnet format --no-restore --verify-no-changes. Pasaron ESLint, TypeScript, Vite, 41/41 Vitest y 120/120 Playwright Chromium. `git diff --check` sin errores, con avisos de conversión LF a CRLF en cinco archivos C#. Sin incidencias funcionales adicionales ni desviaciones de alcance. T04-A aprobada técnicamente en local con 751/751.

### T04-B · Consolidación de visibilidad editorial

**Alcance.** Rama feature/sprint-08-catalog-api, HEAD inicial `81bde81`, árbol limpio y stash `78ceefb`. Pruebas locales de PATCH /api/admin/draft/products/{id}/visibility mediante Kestrel HTTPS, Identity sintético y SQLite físico temporal. Se reutilizaron OperationScenario, sus interceptores y los auxiliares de T02, T03 y T04-A. Sin cambios de producción. El [journal](../Backend/Features/Operations/OperationJournal.Drafts.cs) mantiene la propiedad de la transacción y [RetainsEntry](../Backend/Features/Publishing/MenuRevision.cs) sigue siendo el criterio común de comparación y preparación.

| Garantía | Casos nuevos | Evidencia |
|---|---:|---|
| [Escritores concurrentes](../Backend.Tests/Operations/VisibilityConcurrencyTests.cs) | 8 | Retiro frente a reemplazo de la misma ficha, descarte y publicación en ambos órdenes. Dos retiros distintos sobre la misma versión y una misma intención enviada desde dos sesiones. |
| [Revocación concurrente](../Backend.Tests/Operations/VisibilityAuthorizationTests.cs) | 20 | Sesión individual, permiso edit, desactivación y sello de seguridad. Para cada uno, revocación antes de la escritura o de ambas consultas de recibo, y reserva anterior por escritura, repetición o GET. |
| Fallo antes de confirmar | 2 | Vencimiento del ticket después de guardar y fallo de E/S antes del commit. Se comprueban el estado privado y la vista de una conexión independiente. |
| [Recuperación histórica](../Backend.Tests/Operations/VisibilityPublicationTests.cs) | 1 | Resultado original tras reincorporar y descartar, autor distinto, último instante de retención, vencimiento, limpieza y clave permanente. |
| Ciclo de publicación | 1 | Dos publicaciones reales por HTTPS local, consulta anónima antes y después de cada una, alta retirada antes de su primera publicación y comprobación de recibos históricos. |

**Orden entre escritores.** El primer escritor se detiene antes de confirmar. El segundo llega al inicio de la transacción y queda pendiente. Una conexión independiente ve la ficha y versión originales, la publicación anterior y ningún recibo. Al liberar el primero, el segundo recibe 409 draft_conflict si la intención es distinta. Dos envíos equivalentes reciben el mismo 200 y dejan un solo recibo. El retiro confirmado avanza DraftVersion de 3 a 4. Solo si gana la publicación cambia Sequence de 7 a 8. Se comprobaron identidades, fotos históricas y existencias.

**Autorización.** La pausa previa a la reserva ocurre después del middleware. Si la revocación confirma primero, la intención nueva o el par de peticiones simultáneas de repetición y GET reciben 401 sin revelar draftId. Si el journal tiene la reserva primero, la revocación espera. La operación autorizada devuelve su resultado y los accesos posteriores reciben 401. El autor con sesión nueva sin edit recibe 403 y otro editor con el mismo identificador de operación recibe 404.

**Rollback y 503.** El interceptor confirma que el recibo y la versión 4 están guardados dentro de la transacción, aún invisibles desde otra conexión. Un vencimiento simulado devuelve 401. Una IOException controlada antes de confirmar devuelve 503 authentication_unavailable. En ambos casos permanecen la versión 3, la ficha incluida, los punteros, las fotos, la disponibilidad y la secuencia originales, sin operación confirmada. Tras el 503, GET devuelve 404 y el reintento con la misma clave confirma una vez.

**Retención.** Se compara el cuerpo del 200 original con el de la repetición y con result del GET, junto con status y operationId. Una lectura y repetición justo antes de siete días no prolongan la ventana. Al vencer, GET devuelve 404. Tras retirar los cuerpos, las marcas permanecen y el intento de reutilización devuelve 409 operation_conflict.

**Correspondencia editorial.** Se preparó un producto agotado con StockVersion 2 y Sequence 9. La vista previa muestra el retiro y conserva editable una ficha nueva retirada con precio pendiente sin incluirla en las diferencias. El catálogo sigue mostrando el agotado hasta confirmar. La primera publicación lo oculta y mantiene la ficha histórica. La nueva alta retirada conserva su identidad estable sin ficha sellada, franjas ni disponibilidad. Un borrador nuevo permite reincorporar el producto agotado. Solo la segunda publicación lo devuelve al catálogo con su foto y estado operativo originales. Sequence avanza a 10 y 11, respectivamente. Se comprueban cuatro revisiones selladas y los recibos anteriores. SQLite devuelve `ok` en integrity_check, cero violaciones de claves foráneas, cuatro migraciones aplicadas y veinte triggers guard_*.

**Evidencia reutilizada.** La regresión incluye los [casos de T04-A](#L556) de redundancia en ambos sentidos, clave incompatible, edición del alta retirada y 422 invalid_publication por carta vacía o por alta retirada como único cambio. No se duplicaron. SEG-30 permanece abierto globalmente.

**Límites.** Fallo de persistencia y vencimiento simulados. No se ejecutaron CI remota, Linux, recuperación operativa real ni pruebas de interrupción física. Sin cambios de esquema, triggers, dependencias ni frontend.

**Resultado local.** 783/783, las 751 anteriores y 32 nuevas. Selecciones focalizadas 30/30 y 2/2. Compilación Release de Backend.Tests con --no-restore sin errores ni advertencias. `dotnet test Backend.Tests -c Release --no-build` completó 622/622 xUnit en 5 min 32 s, sin omisiones. Formato y analizadores de Backend y Backend.Tests verificados con dotnet format --no-restore --verify-no-changes. Pasaron ESLint, TypeScript, Vite, 41/41 Vitest y 120/120 Playwright Chromium. `git diff --check` sin errores. Cuatro archivos afectados, tres de pruebas y este documento. No se identificaron defectos de producción ni desviaciones del alcance. T04-B aprobada. T04 cerrada definitivamente en el ámbito técnico local con 783/783.

## S8-T05 · Disponibilidad operativa individual y masiva

**Evaluación y subdivisión aprobadas.** T05-A cubre consulta privada y elegibilidad. T05-B queda reservada para el escritor individual y masivo, auditoría y endpoint comercial. T05-C cubrirá reversión, historial y ruta de deshacer. T05-D consolidará concurrencia, autorización, recuperación y rollback.

**Decisiones comerciales para las fases posteriores.** Una intención individual redundante se rechazará con 422 invalid_batch. Si un lote contiene cualquier elemento redundante, se rechazará íntegro con el mismo error. No se permitirá deshacer una reversión. Solo el autor original con permiso availability vigente podrá deshacer el lote. La reversión dependerá de la revisión y versiones operativas requeridas, con independencia del vencimiento del recibo.

### T05-A · Consulta privada y elegibilidad

**Alcance.** Rama feature/sprint-08-catalog-api, HEAD inicial `8df8774`, árbol limpio y stash `78ceefb`. [Program](../Backend/Program.cs) registra [GET /api/admin/availability](../Backend/Features/Operations/OperationEndpoints.cs). El [journal](../Backend/Features/Operations/OperationJournal.ReadDraft.cs) comparte el ámbito de lectura privada y reutiliza la validación de la [publicación activa](../Backend/Data/PublicMenuReader.cs). Se mantienen las escrituras existentes sin ampliarlas. Ver [contrato](API-CONTRACTS.md#L128), [DTO](API-DTO.md#L69) y [arquitectura](ARQUITECTURA.md#L69).

**Errores.** El contrato general de errores y [API-DTO](API-DTO.md#L97) ya distinguen 503 publication_unavailable cuando falta una publicación válida y 503 authentication_unavailable si no se puede procesar la autenticación con seguridad. La consulta aplica esa distinción después de verificar sesión y permiso. No busca versiones anteriores ni crea existencias.

**Pruebas.** [Siete casos HTTPS](../Backend.Tests/Operations/AvailabilityReadTests.cs) en Kestrel con Identity sintético y SQLite físico temporal. [AuthenticationHost](../Backend.Tests/Authentication/AuthenticationHost.cs) registra la misma ruta. [OperationJournalHost](../Backend.Tests/Operations/OperationJournalHost.cs) y [PublicMenuHost](../Backend.Tests/Catalog/PublicMenuHost.cs) permiten sembrar una versión operativa no nula y distinta de cero sin ejecutar comandos de disponibilidad.

| Garantía | Casos | Evidencia |
|---|---:|---|
| Contrato, permiso exclusivo y ausencia de escrituras | 1 | Sesión con availability sin edit ni publish. Comparación JSON completa y repetible con empate de posición, agotado multifranja, producto disponible, alta privada, retiro en borrador y ficha retirada en la publicación. |
| Sesión y mínimo privilegio | 3 | 401 sin sesión o con ticket revocado, 403 con edit y publish sin availability. Revocación individual tras pasar el middleware y antes de revalidar. Vencimiento tras fijar la instantánea y antes de entregar la lista. |
| Publicación ausente o inconsistente | 2 | Sin publicación y con una disponibilidad ausente en el archivo temporal se obtiene 503 publication_unavailable. Se descarta el conjunto y la fila ausente sigue sin existir. |
| Publicación concurrente y reincorporación | 1 | Se pausa el lector tras SiteState. La publicación del retiro confirma antes de reanudar la lectura, que conserva la versión previa completa. La siguiente lectura excluye la ficha. Reincorporarla en borrador no la devuelve hasta publicar. |

**Integridad.** Dos consultas con PRAGMA data_version estable en una conexión independiente. Permanecen los punteros, la secuencia, el número de revisiones, la versión de borrador, las disponibilidades y los dos recibos de preparación. Ningún StockBatch ni StockChange. Se verificaron cuatro migraciones aplicadas, veinte triggers guard_* y cero violaciones de claves foráneas. En el caso concurrente, las secuencias 7, 8 y 9 corresponden a la revisión original y las dos publicaciones. El producto vuelve agotado con StockVersion 3.

**Límites.** SEG-30 sigue abierto. La matriz integral de revocación y la interacción con escritores operativos quedan para T05-D. No se habilitaron lotes ni reversiones. Sin CI remota, Linux, bases reales ni pruebas de recuperación operativa.

**Resultado local.** 790/790, las 783 anteriores y siete nuevas. Selección focalizada 7/7. Compilación Release de Backend.Tests con --no-restore sin errores ni advertencias. `dotnet test Backend.Tests -c Release --no-build` completó 629/629 xUnit en 5 min 32 s sin omisiones. Formato y analizadores de Backend y Backend.Tests verificados con dotnet format --no-restore --verify-no-changes. Pasaron ESLint, TypeScript, Vite, 41/41 Vitest y 120/120 Playwright Chromium. `git diff --check` sin errores, con dos avisos de conversión LF a CRLF. Doce archivos afectados entre cuatro de producción, cuatro de pruebas y cuatro documentos. Sin incidencias funcionales ni desviaciones de alcance. T05-A aprobada técnicamente en local por el Tech Lead.

### T05-B · Cambio individual y masivo de disponibilidad

**Alcance.** [POST /api/admin/availability/batches](API-CONTRACTS.md#L129) admite uno o varios productos con un mismo destino. [Entrada y resultado 201](API-DTO.md#L71). Se mantiene la autorización independiente con availability, sesión vigente y antiforgery. El [endpoint](../Backend/Features/Operations/OperationEndpoints.cs) entrega la petición al [journal](../Backend/Features/Operations/OperationJournal.cs). Su [método privado](../Backend/Features/Operations/OperationJournal.Availability.cs) prepara el lote ordinario sin referencia de reversión. Se conserva la [propiedad exclusiva de la transacción](ARQUITECTURA.md#L73).

**Diez casos nuevos.** Integración HTTPS local con Kestrel, usuarios sintéticos y SQLite físico temporal. Se reutilizan las pruebas comunes de T06 y de lectura de T05-A. Los casos nuevos comprueban el efecto del escritor comercial.

| Evidencia | Casos | Garantía |
| --- | ---: | --- |
| [Éxito individual y masivo](../Backend.Tests/Operations/AvailabilityBatchTests.cs#L112) | 1 | Tras retirar solo en borrador, el producto sigue siendo elegible. StockVersion pasa de 4 a 5 y después a 6, la del segundo producto de 0 a 1. Sequence pasa de 7 a 8 y a 9. Se cotejan GET privado, catálogo, vista previa, referencias, lote, autor, cambios y recibos. Repetir en otro orden o tras un lote posterior conserva el resultado original. Otra intención recibe 409 operation_conflict. |
| [Precondiciones](../Backend.Tests/Operations/AvailabilityBatchTests.cs#L179) y [datos incompletos](../Backend.Tests/Operations/AvailabilityBatchBoundaryTests.cs#L105) | 2 | 409 revision_conflict por publicación obsoleta. 409 stock_conflict con los identificadores en conflicto por retiro publicado, alta inédita, ausencia o versión obsoleta. 422 invalid_batch por vacío, duplicado o redundancia individual o parcial. Falta de stock solicitado devuelve 409 y fuera de la selección 503 publication_unavailable. Sin reparación, efecto parcial ni recibo. |
| [Entrada y acceso](../Backend.Tests/Operations/AvailabilityBatchBoundaryTests.cs#L22) | 3 | Formato estricto y antiforgery (400), sesión y permiso (401/403), acceso con solo availability, retirada de permiso entre middleware y reserva. Se protege también la repetición y la recuperación. |
| [Retención](../Backend.Tests/Operations/AvailabilityBatchBoundaryTests.cs#L130) | 1 | Otro autor recibe 404. Al vencer los siete días desaparece el acceso al resultado y la clave sigue protegida tras la limpieza. Se conservan lote y cambios. |
| [Rollback](../Backend.Tests/Operations/AvailabilityBatchBoundaryTests.cs#L167) | 3 | Fallos de E/S inyectados tras guardar y antes del commit (503), y vencimiento tras guardar (401). Se recuperan ambos estados, versiones, secuencia e historial, sin recibo recuperable. Tras los fallos de E/S se confirma el reintento con la misma clave. |

**Persistencia y límites.** La prueba del lote confirmó cuatro migraciones y veinte triggers guard_*, integrity_check correcto y foreign_key_check sin filas. Se simularon el reloj y los fallos de E/S. SEG-30 permanece abierto globalmente. Quedan pendientes la matriz integral de concurrencia, revocación y recuperación de T05-D, Linux, CI remota y validaciones operativas reales. Sin reversión ni trabajo de T05-C, T05-D, T07 o T08.

**Archivos.** Nueve en T05-B, los tres de producción y dos de pruebas enlazados arriba, API-CONTRACTS.md, API-DTO.md, ARQUITECTURA.md y este registro. Se preservaron los cambios locales previos de T05-A y dev.ps1 sobre HEAD 8df8774 y el stash 78ceefb. Sin cambios en frontend, dependencias, esquema o triggers.

**Resultado local.** 800/800 incluyendo las 790 anteriores. Selección focalizada 10/10. Compilación Release de Backend.Tests con --no-restore sin errores ni advertencias. Formato y analizadores de Backend y Backend.Tests verificados con dotnet format --no-restore --verify-no-changes. `dotnet test Backend.Tests -c Release --no-build` completó 639/639 xUnit en 11 min 39 s sin omisiones. Pasaron ESLint, TypeScript, Vite, 41/41 Vitest y 120/120 Playwright Chromium. Git diff --check sin errores, con dos avisos LF a CRLF. Sin incidencias funcionales ni desviaciones de alcance. T05-B aprobada técnicamente en local por el Tech Lead.

### T05-C · Reversión íntegra de disponibilidad

**Base.** T05-B aprobada en local con 800/800 sobre HEAD 57422fc. Se preservaron dev.ps1 y el stash 78ceefb. Solo se habilitó [POST /api/admin/availability/batches/{id}/undo](API-CONTRACTS.md#L130), con el [DTO y los errores acordados](API-DTO.md#L85).

**Decisiones D01–D06 aprobadas por el Tech Lead.** Un lote ajeno se oculta con 404 not_found, igual que uno inexistente. Una nueva intención contra un original ya compensado, un lote compensatorio o evidencia histórica incoherente recibe 422 invalid_batch. Se prueban ambos sentidos con lotes independientes. Un historial ordinario heterogéneo se rechaza. Tras vencer y limpiar el recibo, la marca permanente no permite demostrar por sí sola la composición completa del lote ni descartar toda eliminación histórica parcial. Esta limitación [permanece abierta](MODELO-DATOS.md#L234).

**Integración.** El [endpoint](../Backend/Features/Operations/OperationEndpoints.cs) comparte el lector JSON estricto de T05-B. [OperationJournal](../Backend/Features/Operations/OperationJournal.cs) revalida el acceso y resuelve idempotencia antes de consultar el lote. La [validación histórica](../Backend/Features/Operations/OperationJournal.Undo.cs) coteja la operación conservada, las filas del lote y las versiones relacionadas. [OperationVersions](../Backend/Features/Operations/OperationVersions.cs) compara elegibilidad y versiones. El [escritor común](../Backend/Features/Operations/OperationJournal.Availability.cs) prepara todos los cambios, aplica Availability.Change y vincula el lote nuevo al original. Se mantiene la [transacción exclusiva del journal](ARQUITECTURA.md#L77).

**Pruebas focalizadas.** 21/21 por HTTPS local con Kestrel, Identity sintético y SQLite físico temporal. Se reutilizaron la infraestructura de T06 y los controles de persistencia de T05-B.

| Evidencia | Casos | Garantía |
| --- | ---: | --- |
| [Estados y auditoría](../Backend.Tests/Operations/AvailabilityUndoTests.cs#L60) | 4 | Individual y masivo en ambos sentidos. Versiones nuevas, secuencia única, historial original, referencia compensatoria, recibo, consulta privada, menú y vista previa. Repetición, clave aplicada a otro lote, segundo intento y compensación de una compensación. |
| [Precondiciones](../Backend.Tests/Operations/AvailabilityUndoTests.cs#L127) | 2 | El cambio de un producto bloquea todo el lote aun si recupera el mismo estado. Otro producto ajeno puede cambiar. Una publicación posterior bloquea una nueva reversión y permite repetir el resultado confirmado. |
| [Historial sintético incoherente](../Backend.Tests/Operations/AvailabilityUndoBoundaryTests.cs#L30) | 9 | Estados heterogéneos, ausencia total o parcial de cambios, resultado, huella, tipo de operación, estado actual, fecha de la marca y secuencia. Se comprueba rechazo sin reparación ni efecto persistido. |
| [Retención y acceso](../Backend.Tests/Operations/AvailabilityUndoBoundaryTests.cs#L83) | 3 | Reversión tras siete días con y sin limpieza, vencimiento de la compensación y conservación del historial. Formato, autor, sesión, antiforgery, permiso independiente, revocación y recuperación. |
| [Rollback](../Backend.Tests/Operations/AvailabilityUndoBoundaryTests.cs#L169) | 3 | Fallos de E/S tras guardar y antes de confirmar, y vencimiento tras guardar. Se comprueban ambos productos, el producto oculto, la secuencia y la auditoría. Tras fallo de E/S se verifica ausencia del recibo y éxito con la misma clave. |

**Incidencias en las pruebas nuevas.** En la primera selección fallaron seis casos. Un auxiliar esperaba efectos de un comando sintético y una operación editorial reutilizaba la clave comercial del lote. Se verificaron por separado operaciones, secuencia y ausencia de efectos sintéticos, y se usó una clave independiente para el retiro. Después, tres comprobaciones de rollback recibieron 500 por una aserción del interceptor que omitía la tercera disponibilidad oculta. Se cotejaron las tres filas y las versiones afectadas. La selección completa pasó sin alterar las pruebas anteriores ni los controles de SQLite.

**Archivos y límites.** Cinco archivos de producción, dos de pruebas y cinco documentos (API-CONTRACTS, API-DTO, ARQUITECTURA, MODELO-DATOS y este sprint). Sin cambios de dependencias, migraciones, triggers ni frontend. Se verificaron cuatro migraciones aplicadas, veinte triggers guard_*, integrity_check correcto y foreign_key_check sin filas. SEG-30 sigue abierto globalmente. La matriz integral de concurrencia, revocación y recuperación queda para T05-D. Se simularon el reloj y los fallos de E/S. No se ensayaron cortes físicos, recuperación operativa real, Linux ni CI remota.

**Resultado local.** 821/821, las 800 anteriores y 21 nuevas. Compilación Release de Backend.Tests con --no-restore sin errores ni advertencias. Formato y analizadores de Backend y Backend.Tests verificados con dotnet format --no-restore --verify-no-changes. `dotnet test Backend.Tests -c Release --no-build` completó 660/660 xUnit en 6 min 24 s sin omisiones. Pasaron ESLint, TypeScript, Vite, 41/41 Vitest y 120/120 Playwright Chromium. `git diff --check` sin errores, con dos avisos LF a CRLF. T05-C aprobada técnicamente en local por el Tech Lead.

### T05-D · Consolidación de garantías operativas

**Base y alcance.** T05-C aprobada con 821/821 en la rama feature/sprint-08-catalog-api, HEAD f075e2d. Se añadieron tres archivos de pruebas y se actualizó únicamente este documento. HTTPS local, Kestrel, Identity sintético y SQLite físico temporal con el host de integración existente. Sin cambios de producción, contratos, esquema, triggers, dependencias ni frontend.

**Cobertura reutilizada.** [T05-A](#L610) cubre consulta, permiso, vencimiento y elegibilidad. [T05-B](#L631) y [T05-C](#L651) cubren formato, antiforgery, acceso con availability sin edit ni publish, aislamiento por autor, correspondencia del recibo, historial, caducidad a siete días, limpieza y marcas permanentes. Se conservan los casos de compensación tras el vencimiento con y sin limpieza, prohibición de deshacer una compensación y rechazo de inconsistencias detectables. Ambos escritores tienen pruebas de fallo de E/S tras guardar y antes de confirmar, rollback por vencimiento, ausencia del recibo y reintento con la misma clave tras fallo de E/S.

**Matriz nueva.** 56 casos focalizados. Se reutilizaron OperationScenario, OperationProbe, MenuBarrier y los mecanismos de revocación de T03/T04. La prueba pausa al primer escritor antes del commit y espera a que el segundo llegue al inicio de la transacción. Una lectura independiente comprueba el estado anterior antes de liberar al primero. Las barreras fijan el orden. Los límites de espera solo detectan bloqueos.

| Escenario | Casos | Resultado por orden |
| --- | ---: | --- |
| [Lotes coincidentes e independientes](../Backend.Tests/Operations/AvailabilityRaceTests.cs#L143) | 4 | Individual antes de masivo o viceversa, el primero recibe 201 y el segundo 409 stock_conflict únicamente por el producto común. Si pierde el masivo, el producto libre conserva estado y versión. Con selecciones independientes ambos reciben 201 en cualquiera de los órdenes y la secuencia avanza dos veces. |
| [Cambio, compensación e idempotencia](../Backend.Tests/Operations/AvailabilityRaceTests.cs#L143) | 7 | Cambio frente a reversión en ambos órdenes, solo el primero confirma y el segundo recibe 409 stock_conflict. Dos intenciones de deshacer producen 201 y 422 invalid_batch. Dos envíos equivalentes del lote reordenado o de la compensación devuelven el mismo 201 y un solo efecto. Compartir clave entre cambio y compensación produce 409 operation_conflict para el segundo en ambos órdenes. |
| [Publicación, retiro y reincorporación](../Backend.Tests/Operations/AvailabilityPublicationRaceTests.cs#L45) | 4 | Si publica primero, el lote o la compensación recibe 409 revision_conflict sin recibo. Si cambia primero el stock, confirman ambos en secuencias consecutivas. La ficha retirada desaparece de ambas consultas y reaparece al publicar su reincorporación con la última versión y estado confirmados. Se cotejan fotos, revisiones y recibos tras ambas publicaciones. |
| [Lecturas pública y administrativa](../Backend.Tests/Operations/AvailabilityPublicationRaceTests.cs#L105) | 2 | Ambas consultas fijan su instantánea antes del commit masivo o compensatorio y se reanudan después. Conservan la vista anterior completa. Las consultas nuevas coinciden en la revisión, secuencia y ambos estados. Se cotejan versiones privadas, borrador y vista previa sin cambios. |
| [Autorización de ambos escritores](../Backend.Tests/Operations/AvailabilityRevocationTests.cs#L26) | 39 | Se completan 40 combinaciones con el [caso ya existente](../Backend.Tests/Operations/AvailabilityBatchBoundaryTests.cs#L84) de retirada del permiso antes de un lote nuevo. |

**SEG-30 abierto globalmente.** Dos escritores por cuatro revocaciones (sesión individual, retirada de availability, desactivación y rotación global del sello) por cinco órdenes. Si la revocación confirma antes de la reserva, la intención nueva, la repetición y la recuperación reciben 401 sin divulgar datos del lote. Si la escritura llega primero a la confirmación o la repetición o recuperación alcanzan la consulta de Operations tras revalidar, la revocación espera. La solicitud en curso obtiene el resultado autorizado y los accesos posteriores con la sesión revocada reciben 401. Se comprueba el contenido persistido incluso cuando se pierde el acceso HTTP.

**Correspondencia física.** [Comprobación compartida](../Backend.Tests/Operations/AvailabilityRaceTests.cs#L52) de autor, operación, estado HTTP, resultado, lote, referencia de compensación, cambios, versiones, existencias y secuencia desde los datos iniciales de cada escenario. Los conflictos con clave nueva dejan la recuperación en 404. En la colisión de clave se conserva el recibo ganador. Cuatro migraciones, veinte triggers guard_*, integrity_check correcto y foreign_key_check sin filas.

**Límites.** Tras limpiar el recibo, la marca permanente no demuestra la composición original completa ni permite descartar toda eliminación histórica parcial. Se conserva la [limitación de T05-C](MODELO-DATOS.md#L234). Las pruebas de fallos y reloj son controladas. Sin CI remota, Linux, recuperación operativa real ni interrupciones físicas. T07 y T08 no iniciadas.

**Resultado local.** 877/877, las 821 anteriores y 56 nuevas. Selecciones focalizadas de 11, 39 y 6 casos, todas satisfactorias. Compilación Release de Backend.Tests con --no-restore sin errores ni advertencias. Formato y analizadores de Backend y Backend.Tests verificados con dotnet format --no-restore --verify-no-changes. `dotnet test Backend.Tests -c Release --no-build` completó 716/716 xUnit en 8 min 8 s sin omisiones. Pasaron ESLint, TypeScript, Vite, 41/41 Vitest, 120/120 Playwright Chromium y `git diff --check`. Sin defectos de producción observados en la matriz. T05-D aprobada técnicamente en local por el Tech Lead. S8-T05 cerrada íntegramente en el ámbito técnico local, con regresión de 877/877 pruebas.

## S8-T07 · Historial y restauración editorial

**Autorización.** El Tech Lead aprobó la evaluación y la división en T07-A (historial), T07-B (restauración) y T07-C (consolidación). Solo se autorizó implementar T07-A. Base e545991 en feature/sprint-08-catalog-api tras el cierre técnico local de T05 con 877/877.

| Decisión aprobada | Alcance |
| --- | --- |
| D01 | La creación ordinaria mantiene edit. Restaurar exigirá edit y publish simultáneamente en el acceso, la revalidación, la repetición y la recuperación. |
| D02 | El historial omite la publicación vigente y todas las revisiones sin publicar. PublishedAtUtc descendente, Id ascendente en empates. Sin fuentes se devuelve una colección vacía. |
| D03 | Para restauración, fuente inexistente o no publicada devuelve 404 not_found, vigente 409 revision_conflict, inconsistente 503 publication_unavailable y borrador activo 409 draft_conflict. |
| D04 | Copia exacta de la fuente en un borrador nuevo, con la publicación vigente como base. Se excluyen las fichas incorporadas después sin alterar sus identidades, disponibilidad ni historial persistidos. Publicación posterior explícita. |

**Límite de auditoría.** RestoredFromId identifica la fuente. El borrador registra a quien lo crea, pero al publicarse AuthorId pasa a identificar al publicador. La marca permanente de operación conserva autor y clave tras la limpieza del recibo, sin el tipo ni el resultado que vinculaba la operación al borrador. El modelo no garantiza atribuir permanentemente la restauración a su autor. T07-A no modifica el esquema.

### T07-A · Historial editorial privado

[GET /api/admin/publications](API-CONTRACTS.md#L127) comparte la ruta del POST de publicación y exige solo publish. [DraftEndpoints](../Backend/Features/Publishing/DraftEndpoints.cs) registra el GET. [OperationJournal](../Backend/Features/Operations/OperationJournal.ReadDraft.cs#L14) reutiliza ReadSnapshotAsync para revalidar sesión y permiso, consultar SiteState y materializar el [DTO](API-DTO.md#L65) en una misma instantánea WAL de solo lectura. Comprueba el vencimiento antes de devolver el resultado. La proyección SQL se limita a los tres campos contratados. Se conservan no-store y los errores privados existentes. sourceRevisionId sigue rechazado.

**Evidencia local.** Seis casos focalizados en [PublicationHistoryTests](../Backend.Tests/Operations/PublicationHistoryTests.cs), con Kestrel HTTPS, Identity sintético y SQLite físico temporal.

| Caso | Garantía comprobada |
| --- | --- |
| [Sin historial](../Backend.Tests/Operations/PublicationHistoryTests.cs#L24) | Colección vacía sin revisiones, con el primer borrador y tras su primera publicación. |
| [Proyección y solo lectura](../Backend.Tests/Operations/PublicationHistoryTests.cs#L40) | Usuario con publish sin edit ni availability. Dos autores, fechas UTC, empate por Id, publicación vigente y borrador excluidos, igualdad exacta del JSON y no-store. Dos consultas sin cambio en PRAGMA data_version desde otra conexión. Se cotejan punteros, versión del borrador, secuencia, operaciones y lote. |
| [Acceso](../Backend.Tests/Operations/PublicationHistoryTests.cs#L109) | 401 sin sesión o con sesión revocada. 403 con sesión nueva sin publish. |
| [Revalidación y vencimiento](../Backend.Tests/Operations/PublicationHistoryTests.cs#L129) | Dos órdenes controlados. Retirada de publish tras el middleware y antes de consultar la sesión, o vencimiento antes de materializar las revisiones. Ambos devuelven 401 sin metadatos históricos. |
| [Publicación concurrente](../Backend.Tests/Operations/PublicationHistoryTests.cs#L153) | El lector se pausa tras leer el puntero. Otro cliente publica antes de reanudar la consulta. La respuesta en curso conserva el historial anterior y la siguiente incluye la antigua publicación vigente y excluye la nueva. |

**Límites.** SEG-30 permanece abierto globalmente. Se mantiene la [limitación histórica de T05-C](MODELO-DATOS.md#L234). La proyección de metadatos no acredita la restauración ni valida la recuperabilidad física de las fotografías. T07-B, T07-C y T08 no iniciadas. Sin CI remota, Linux ni validación operativa real.

**Resultado local.** 883/883, las 877 anteriores y seis nuevas. Selección específica 6/6. Compilación Release de Backend.Tests con --no-restore sin errores ni advertencias. Formato y analizadores en ambos proyectos con dotnet format --no-restore --verify-no-changes. `dotnet test Backend.Tests -c Release --no-build` completó 722/722 xUnit en 7 min 35 s sin omisiones. Pasaron ESLint, TypeScript, Vite, 41/41 Vitest y 120/120 Playwright Chromium. Cuatro migraciones aplicadas y veinte triggers guard_*, integrity_check correcto y foreign_key_check sin filas. `git diff --check` sin errores con dos avisos LF a CRLF. Seis archivos afectados entre producción, pruebas y documentación. T07-A aprobada técnicamente por el Tech Lead. HEAD de cierre 215995b.

### T07-B · Restauración editorial transaccional

**Base.** T07-A aprobada con 883/883 en feature/sprint-08-catalog-api, HEAD 215995ba892b8854acc0d30561ea8451b0e0e822. Alcance limitado a [POST /api/admin/draft](API-CONTRACTS.md#L115) y su [DTO](API-DTO.md#L56). Se preservan el cambio previo de dev.ps1 y el stash 78ceefb.

**Identificación y autorización.** [DraftEndpoints](../Backend/Features/Publishing/DraftEndpoints.cs) conserva draft.create y el contenido vacío de su huella para creación ordinaria. Una fuente válida selecciona draft.restore e incorpora su UUID normalizado en la intención. El cliente no elige el tipo. [OperationRequest](../Backend/Features/Operations/OperationFingerprint.cs) comprueba edit y publish en conjunto. [OperationJournal](../Backend/Features/Operations/OperationJournal.cs) revalida sesión y permisos bajo la reserva y exige los permisos del tipo registrado antes de divulgar un recibo vigente, incluso si la solicitud intenta reutilizar la clave como creación ordinaria. La recuperación sigue limitada al autor.

**Transacción.** Tras resolver idempotencia, [OperationVersions](../Backend/Features/Operations/OperationVersions.cs) comprueba la ausencia de borrador. [StageDraftAsync](../Backend/Features/Operations/OperationJournal.Drafts.cs) distingue fuente y base, valida el sellado, referencias y contenido, y reutiliza SnapshotAsync, MenuDraft y RevisionMapping.AddDraft. La copia nace con identidad nueva y versión cero. RestoredFromId apunta a la fuente y BaseRevisionId a la publicación vigente bajo la reserva. Solo se mueve DraftRevisionId. El journal guarda la copia y el recibo, comprueba vencimiento y confirma en la misma transacción. No se incrementa Sequence hasta la publicación explícita.

**Evidencia específica.** 14/14 casos locales con HTTPS, Identity sintético, Kestrel y SQLite físico temporal. Se reutilizaron las pruebas existentes de JSON ambiguo, creación ordinaria y publicación.

| Cobertura | Casos | Garantía comprobada |
| --- | ---: | --- |
| [Copia y publicación](../Backend.Tests/Operations/DraftRestoreTests.cs#L71) | 1 | Comparación del DTO de productos y horario con la fuente, incluida excepción, referencias y visibilidad. Vista previa contra la vigente con reaparición, desaparición de alta posterior y cambios de precio y horario. Catálogo intacto hasta publicar. Segundo autor sin acceso al recibo confirma y queda como publicador. Producto reincorporado disponible en versión 5 y agotado en versión 1. Se cotejan ambos lotes y el stock de todas las identidades. |
| [Precondiciones e integridad](../Backend.Tests/Operations/DraftRestoreBoundaryTests.cs#L16) | 6 | Borrador activo, fuente inexistente, no publicada o vigente y formato inválido. Cinco fuentes sintéticas inconsistentes con semana incompleta, disponibilidad ausente, precio pendiente, foto sin validar o carta vacía. Rechazo íntegro sin reparación, sin desactivar restricciones. |
| [Autorización](../Backend.Tests/Operations/DraftRestoreAuthorizationTests.cs) | 3 | Retirada de edit y publish por separado, intención nueva, repetición, consulta y reclasificación con la misma clave. Editar y crear normalmente con solo edit como permiso editorial. Anónimo, antiforgery ausente y retirada de publish entre middleware y reserva. |
| [Claves y retención](../Backend.Tests/Operations/DraftRestoreBoundaryTests.cs#L101) | 1 | Reordenación del JSON y UUID equivalente, otra fuente, cambio de modalidad en ambos sentidos, reproducción tras descarte y recreación, vencimiento a siete días, limpieza y marcas permanentes. |
| [Atomicidad](../Backend.Tests/Operations/DraftRestoreBoundaryTests.cs#L147) | 3 | Fallos de E/S inyectados después de guardar o antes de confirmar, y vencimiento después del guardado. Se comprueban copia, fichas, semana, punteros, secuencia y recibo. Reintento con la misma clave tras ambos fallos de E/S. |

**Incidencias de validación.** El montaje inicial de la prueba integral usó la revisión anterior en el primer lote tras publicar. El escritor devolvió 409 y se corrigió la referencia del escenario. También se repuso una importación necesaria de StockStatus en la prueba y se ajustó el formato de una inicialización. Sin cambios en controles ni pruebas previas para resolver estas incidencias.

**Límites.** SEG-30 sigue abierto. La matriz integral de concurrencia y revocación queda para T07-C. Se conserva el [límite de auditoría del restaurador](#L710) y el [límite histórico de T05-C](MODELO-DATOS.md#L234). Se validaron referencias fotográficas y metadatos, no la recuperación física de archivos. Sin CI remota, Linux, recuperación operativa ni interrupciones físicas. T07-C y T08 no iniciadas.

**Resultado local.** 897/897, las 883 anteriores y 14 nuevas. Compilación Release de Backend.Tests con --no-restore sin errores ni advertencias. Formato y analizadores de Backend y Backend.Tests verificados con dotnet format --no-restore --verify-no-changes. `dotnet test Backend.Tests -c Release --no-build` completó 736/736 xUnit en 6 min 56 s sin omisiones. Pasaron ESLint, TypeScript, Vite, 41/41 Vitest y 120/120 Playwright Chromium. Se comprobaron cuatro migraciones, veinte triggers guard_*, integrity_check correcto y foreign_key_check sin filas. `git diff --check` sin errores con tres avisos LF a CRLF. Doce archivos afectados entre cinco de producción, tres de pruebas y cuatro documentos. T07-B aprobada técnicamente por el Tech Lead. HEAD de cierre f72eb78.

### T07-C · Consolidación de historial y restauración editorial

**Base y alcance.** Rama feature/sprint-08-catalog-api, HEAD f72eb78b95503a0599fa708dd07553052c36b4af. El Tech Lead aprobó T07-B con 897/897. Cuatro archivos de integración nuevos y este registro. Se preservaron dev.ps1 y el stash 78ceefb. Sin cambios de producción, esquema, triggers, dependencias ni frontend.

**Método.** Kestrel por HTTPS, Identity y datos sintéticos sobre SQLite físico temporal. Se reutilizaron OperationScenario, OperationProbe, MenuBarrier y RevokeOperationAccess. El [control de orden](../Backend.Tests/Operations/RestoreEditorialRaceTests.cs#L22) pausa al primero antes de confirmar, o tras reservar si va a rechazar por borrador activo. Comprueba que el segundo alcanza el inicio de su transacción sin terminar y libera al primero. Los límites de espera solo detectan bloqueos. Se cotejan los resultados con las filas confirmadas y los recibos.

#### Matriz editorial e idempotencia

| Estado inicial e interacción | Casos | Resultado observado |
| --- | ---: | --- |
| [Sin borrador, dos dispositivos](../Backend.Tests/Operations/RestoreEditorialRaceTests.cs#L58) | 9 | Con claves distintas, creación ordinaria frente a restauración y dos fuentes históricas frente a frente en ambos órdenes. El primero recibe 201 y el segundo 409 draft_conflict. Con clave compartida, cambiar modalidad o fuente produce 409 operation_conflict en ambos órdenes. Dos representaciones equivalentes devuelven el mismo 201. Un solo borrador y un único recibo de creación, con la base, fuente, autoría editorial y ficha correspondientes al ganador. |
| [Borrador restaurado activo](../Backend.Tests/Operations/RestoreEditorialRaceTests.cs#L127) | 6 | Si la restauración nueva reserva primero, recibe 409 draft_conflict y la edición, descarte o publicación posterior conserva su efecto. Si edita primero, la nueva restauración sigue bloqueada y la versión editada permanece. Si descarta primero, se puede restaurar con la misma base. Si publica primero, la nueva copia usa la publicación recién confirmada como base. En todos los casos se repite y recupera el recibo de la primera restauración sin recrear su borrador. |
| [Lecturas durante restauración y publicación](../Backend.Tests/Operations/RestoreSnapshotTests.cs#L15) | 1 | Antes del commit de la restauración el borrador sigue ausente, y tanto el historial como el catálogo permanecen intactos. Tras restaurar, la comparación muestra la reincorporación y la desaparición del producto posterior. Al cruzar el commit de publicación, historial, comparación y catálogo conservan sus instantáneas previas. Las consultas nuevas muestran la revisión desplazada en el historial, ausencia de borrador y la carta restaurada con el producto agotado. Se verifican autoría, procedencia, base y referencias de foto. |

#### Matriz operativa

[Ocho casos](../Backend.Tests/Operations/RestoreStockRaceTests.cs#L41) cruzan un lote masivo o su compensación con dos etapas editoriales y dos órdenes. El lote incluye una ficha compartida y otra posterior a la fuente.

| Interacción | Primero el escritor editorial | Primero el escritor operativo |
| --- | --- | --- |
| Restauración frente a lote o compensación | Ambos confirman. El cambio posterior a la copia se conserva al publicar. | Ambos confirman. La copia conserva la versión operativa confirmada. |
| Publicación del borrador restaurado frente a lote o compensación | Publicación 201. Operación con revisión desplazada 409 revision_conflict, sin recibo ni efecto parcial. | Lote o compensación 201 y publicación 201. Dos avances consecutivos de Sequence. |

La restauración no avanza Sequence. La ficha reincorporada conserva disponibilidad y versión 1, aun cuando estaba agotada en el momento de la fuente. El producto posterior permanece en Products, la revisión desplazada y Availability con su versión y su historial confirmado. Solo se excluye de la carta restaurada. Un nuevo lote sobre la nueva revisión recibe 409 stock_conflict por la ficha excluida y, cuando corresponde, por versión obsoleta de la compartida. Se comprueban los identificadores en conflicto, la ausencia del recibo y la conservación de todo el estado. Se cotejan recibos y cambios originales y compensatorios, punteros, secuencia, cuatro migraciones, veinte triggers guard_*, integrity_check correcto y foreign_key_check sin filas.

#### Matriz de autorización y revocación

[26 casos nuevos](../Backend.Tests/Operations/RestoreRevocationTests.cs#L37). Cinco formas de revocación por cinco órdenes de autorización. Se reutilizó el [caso de T07-B](../Backend.Tests/Operations/DraftRestoreAuthorizationTests.cs#L55) de retirada de publish antes de la reserva y se añadieron 24 combinaciones. Dos casos adicionales ejercitan el vencimiento después de revalidar y antes de devolver el recibo.

| Momento | Resultado |
| --- | --- |
| Revocación individual, rotación global del sello, desactivación, retirada de edit o retirada de publish antes de reservar | La intención nueva recibe 401 sin crear copia ni recibo. Con recibo previo, la repetición y la recuperación en espera reciben 401 sin divulgarlo ni modificarlo. |
| Escritor autorizado antes de revocar | La revocación espera al commit. Una sola restauración 201. Repetición y recuperación posteriores con esa sesión reciben 401. |
| Repetición o recuperación autorizada antes de revocar | La reserva protege la consulta de Operations. Se devuelve exactamente el resultado previo, después se confirma la revocación y los accesos posteriores se deniegan. |
| Vencimiento durante la repetición o recuperación | 401 sin datos del resultado. La copia y el recibo anteriores permanecen intactos. |

**Evidencia reutilizada.** [T07-A](#L712) comprueba acceso al historial con publish sin edit ni availability. [T07-B](#L730) acredita creación ordinaria y edición posterior con edit, rechazo de reclasificación, aislamiento por autor, denegación con sesión nueva sin uno de los permisos, antiforgery, vencimiento al guardar, rollback y reintento, expiración y limpieza con marca permanente. También acredita publicación por un autor distinto. Se mantienen las pruebas de [T05-D](#L675) para integridad de lotes y compensaciones.

**Límites.** SEG-30 permanece abierto globalmente. Se mantienen el [límite de atribución permanente del restaurador](#L710) y el [límite de composición histórica del lote tras limpieza](MODELO-DATOS.md#L234). Solo se comprobaron metadatos y referencias fotográficas. No se ejecutaron CI remota, Linux, recuperación física de fotografías ni validaciones operativas reales. T08 no iniciada.

**Resultado técnico local.** 947/947, las 897 anteriores y 50 nuevas. Selecciones específicas satisfactorias de 15 casos editoriales, 26 de autorización, ocho operativos y uno de lectura. Compilación Release de Backend.Tests con --no-restore sin errores ni advertencias. Formato y analizadores de Backend y Backend.Tests verificados con dotnet format --no-restore --verify-no-changes. `dotnet test Backend.Tests -c Release --no-build` completó 786/786 xUnit en 15 min 50 s sin omisiones. Pasaron ESLint, TypeScript, Vite, 41/41 Vitest, 120/120 Playwright Chromium y `git diff --check`. Sin defectos de producción observados durante la consolidación. El Tech Lead aprobó T07-C y el cierre integral de T07.

## S8-T08 · Consolidación transversal y cierre técnico local

El Tech Lead aprobó T07-C y el cierre integral de T07 en `a1d7c5463aa4e8af247d0f1269050fe900d75aa2`, rama `feature/sprint-08-catalog-api`. Línea base de T08 de 947 pruebas. El Tech Lead aprobó T08 y el cierre técnico local del Sprint 8. Las ocho tareas están aprobadas y cerradas en ese ámbito.

### Matriz de aceptación

Criterios del [roadmap](ROADMAP.md#L112) y de [gestión de carta](GESTION-CARTA.md#L75). «Local» significa acreditado técnicamente en local. Las referencias remiten a las matrices reutilizadas.

| Tarea | Criterio | Estado | Evidencia |
|---|---|---|---|
| T01 | Última carta publicada y selección por franja | Local | [Menú](#L80) y [lecturas concurrentes](#L531). Una instantánea para revisión, horario, secuencia y disponibilidad. Sin borradores ni campos privados. |
| T02 | Guardar borradores privados y rechazar ediciones inválidas o sin permiso | Local | [Ciclo de vida](#L351), [edición](#L379) y [recuperación](#L410). Un solo borrador, versión común de productos y horario, descarte sin perder referencias. |
| T03 | Revisar diferencias y publicar lo revisado | Local | [Publicación](#L449) y [concurrencia](#L531). Identidad, versión y base verificadas. Sellado inmutable, punteros, secuencia, primeras existencias y recibo atómicos. |
| T04 | Retirar, conservar y reincorporar fichas | Local | [Visibilidad](#L576). Sin borrado físico. El cambio se hace público al publicar y conserva identidades, fotos referenciadas y stock. |
| T05 | Aplicar el lote confirmado individual o masivo, rechazar conflictos íntegramente y deshacer | Local | [Cruces operativos](#L675). Compensación única del autor con revisión y versiones vigentes. Un agotado sigue visible. La interacción de confirmación en pantalla corresponde a S9. |
| T06 | Detectar conflictos y registrar operaciones sin duplicar efectos | Local | [Journal](#L230), [correcciones](#L305) y matrices de escritores T02–T07. Aislamiento por autor, autorización transaccional, revocación, vencimiento, rollback, recuperación y marca tras siete días. |
| T07 | Consultar historial y restaurar sin retroceder existencias | Local | [Historial](#L712), [restauración](#L730) y [cruces](#L754). Fuente histórica, base vigente, borrador nuevo y publicación explícita. |
| T08 | Probar contratos, errores, lotes y persistencia entre días | Local | Matrices anteriores y [cambio de día](../Backend.Tests/Operations/AvailabilityBatchTests.cs#L82). Alcance del 503 ratificado. |

**Única prueba añadida.** La prueba de calendario de T01 comprobaba una proyección. Ahora un lote HTTP confirma Agotado en SQLite físico temporal. Dos contextos nuevos ejecutan el lector público con reloj sintético a las 04:59:59 y 05:00:00 UTC del 1 de enero de 2027. Cambia la fecha de Bogotá y se conservan producto, estado, revisión y secuencia. Se cotejan la lectura administrativa, repetición y recuperación HTTP, un lote, un cambio, un recibo, versiones y punteros. No se simula un reinicio físico.

### Correspondencia contractual para S9

Se compararon [HTTP](API-CONTRACTS.md#operaciones-privadas) y [DTO](API-DTO.md#sesión-y-mutaciones) con los registros de rutas, validadores y [resultados](../Backend/Features/Operations/OperationSuccess.cs), junto con la regresión de los contratos. Se verificaron los cinco ejemplos JSON, los UUID y la correspondencia de productos y versiones entre solicitud, conflicto y éxito alternativo. Se corrigieron ejemplos abreviados y se distinguieron las rutas futuras. Sin cambios de comportamiento.

- [Menú](../Backend/Features/Catalog/PublicMenuEndpoints.cs) público y 14 combinaciones administrativas de método y ruta. Cinco consultas y nueve escrituras privadas. Las cuatro [rutas de sesión](API-CONTRACTS.md#sesión-privada-y-permisos) son de soporte. HTTPS, cookies y token ligado a la identidad en cada escritura. [EditorialAccess](../Backend/Features/Authentication/EditorialAccess.cs) protege la respuesta privada con no-store. El menú aplica no-store por separado.
- [Borrador y publicaciones](../Backend/Features/Publishing/DraftEndpoints.cs) y [operaciones](../Backend/Features/Operations/OperationEndpoints.cs) separan edit, publish y availability. [draft.restore](../Backend/Features/Operations/OperationFingerprint.cs#L21) exige edit y publish incluso al repetir y recuperar. El historial exige publish. El recibo exige autor y permisos originales vigentes.
- DraftVersion comienza en cero por borrador y aumenta al editar. StockVersion avanza por producto al cambiar o compensar, incluso si vuelve al estado anterior. Sequence avanza una vez por publicación o lote confirmado. La vista previa, la restauración y los reintentos equivalentes no la incrementan. [Precondiciones](../Backend/Features/Operations/OperationVersions.cs) y [errores y reconciliación](API-DTO.md#errores-comprobables) distinguen formato, CSRF, acceso, ausencia, cuatro conflictos 409, rechazo comercial e indisponibilidad.

**Evidencia local del 503.** La falta de publicación válida en el menú y en disponibilidad se comunica como publication_unavailable. En cambio, [OperationJournal](../Backend/Features/Operations/OperationJournal.cs#L169) agrupa fallos de SQLite, E/S y otros errores de persistencia bajo authentication_unavailable, incluso con sesión ya validada. También lo usa si falta el archivo o el SiteState es inválido. Es la observación previa de [T03](#L522) y [T04](#L592), reproducida por las [pruebas de rollback](../Backend.Tests/Operations/AvailabilityBatchBoundaryTests.cs#L170).

**Decisión contractual ratificada por el Tech Lead.** `503 authentication_unavailable` puede indicar indisponibilidad temporal de la infraestructura necesaria para completar una operación privada, incluso con una sesión validada correctamente. El código por sí solo no implica que la sesión sea inválida. El panel administrativo debe conservar la cookie y evitar el cierre automático por este motivo. Se mantienen las respuestas y el comportamiento existentes. Ver [contrato HTTP](API-CONTRACTS.md#errores) y [recuperación de escrituras](API-DTO.md#errores-comprobables).

### Riesgos y alcance del cierre

- [SEG-30 y SEG-52 a SEG-58](#L71) conservan su clasificación. SEG-30 sigue abierto globalmente. El cruce de medianoche aporta evidencia directa a SEG-54. La regresión no cierra riesgos por sí sola.
- Persisten el [límite de auditoría del restaurador](#L710) y el [límite histórico de T05-C](MODELO-DATOS.md#L234). Tras limpiar el recibo, la marca sola no demuestra la composición original completa ni descarta toda eliminación parcial del lote.
- Pendientes CI remota, Linux, capacidad, validaciones operativas reales, respaldo, restauración de copias, recuperación física de fotografías e interrupciones físicas. No aplican al cierre local la integración administrativa de S9 ni las rutas de fotos, galería y sitio de S10. Las pruebas actuales de navegador cubren el frontend existente.

### Validación de T08

| Windows local | xUnit | Vitest | Playwright Chromium | Total |
|---|---:|---:|---:|---:|
| [Inicio de S8](SPRINT-07.md#L666) | 335 | 41 | 120 | 496 |
| Cierre aprobado de T07-C | 786 | 41 | 120 | 947 |
| T08 | 787 | 41 | 120 | **948/948** |

- `dotnet build Backend.Tests -c Release --no-restore` sin errores ni advertencias. `dotnet format` con `--no-restore --verify-no-changes` satisfactorio en Backend y Backend.Tests, incluidos analizadores.
- Prueba focalizada satisfactoria, incluida una sola vez en el total. `dotnet test Backend.Tests -c Release --no-build` en 17 min 20 s sin omisiones. SQLite físico temporal y datos sintéticos. [Auditoría](../Backend.Tests/Operations/AvailabilityRaceTests.cs#L52) con integrity_check correcto y [comprobación](../Backend.Tests/Operations/PublicationTests.cs#L63) sin infracciones de claves foráneas, cuatro migraciones aplicadas y veinte triggers guard_*.
- ESLint, Vitest, TypeScript sin emisión, Vite y Playwright correctos. `git diff --check` sin errores. Git avisa de conversión futura de LF a CRLF en el archivo de pruebas.
- Archivos de T08 limitados a [AvailabilityBatchTests.cs](../Backend.Tests/Operations/AvailabilityBatchTests.cs), [API-CONTRACTS.md](API-CONTRACTS.md), [API-DTO.md](API-DTO.md) y este registro. Cambio previo en dev.ps1 intacto y stash 78ceefb preservado. Sin escrituras en Git.

**Cierre técnico local aprobado.** La regresión final de 948/948 suma 452 pruebas sobre las 496 iniciales y una sobre T07-C. La base contractual queda preparada para Sprint 9. El cierre documental conserva la prueba de T08 y los resultados de la última regresión, sin repetirla. Sprint 9 no se ha iniciado. La preparación para producción sigue pendiente y no se autoriza el despliegue.
