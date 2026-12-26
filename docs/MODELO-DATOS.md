# Diseño de datos aprobado · Sprint 6, tarea 6

Diseño para S7–S10. S7 T06-A/B define el modelo EF y lo verifica en archivos SQLite temporales. T06-D aporta la migración inicial, T07-B incorpora AddAdministrativeIdentity y T07-E2.1 agrega [AddAdministrativeSessions](#sesiones-administrativas-t07-e21). S8-T06-A agrega [AddCommercialOperations](#persistencia-comercial-de-s8-t06-a). Las cuatro se verificaron en SQLite temporal. Aún no hay usuarios ni base comercial inicializada. Las 13 fichas de muestra y sus precios ilustrativos no se importarán a producción. Ver [operaciones acordadas](GESTION-CARTA.md) y [contratos](API-CONTRACTS.md).

## Persistencia inicial

Se acuerda EF Core 10 con SQLite en un volumen local persistente y una instancia de la API. Daniel será el único editor inicial, con cambios ocasionales y acceso desde varios dispositivos. Un lote corto puede resolverse en una transacción. SQLite admite un escritor por archivo a la vez. Reconsiderar PostgreSQL antes de desplegar varias instancias con escritura o si las esperas por bloqueo son recurrentes. Un cambio de proveedor requerirá migrar datos y volver a probar consultas y concurrencia. [Criterios de SQLite](https://www.sqlite.org/whentouse.html).

Alternativas consideradas: PostgreSQL ofrece margen para escrituras simultáneas a cambio de operar otro servicio. SQL Server también es viable si el alojamiento ya lo proporciona. No existe ese requisito ni un proveedor contratado. La propuesta queda condicionada a que el alojamiento garantice disco persistente y respaldo externo.

## Relaciones

El diagrama muestra las relaciones centrales. Los nombres son provisionales. Una revisión contiene una copia completa del contenido editorial para facilitar la comparación y recuperación con un catálogo pequeño.

```mermaid
erDiagram
    Revision ||--o{ ProductEntry : contiene
    Product ||--o{ ProductEntry : conserva
    Product ||--o| Availability : comparte
    ProductEntry ||--o{ ProductSlot : asigna
    Slot ||--o{ ProductSlot : identifica
    Revision ||--o{ WeeklyDay : define
    Revision ||--o{ SpecialDay : sustituye
    Revision ||--o{ GalleryItem : incluye
    Revision ||--o{ Milestone : relata
    Revision ||--o{ Channel : ofrece
    Photo o|--o{ ProductEntry : ilustra
    Photo ||--o{ GalleryItem : muestra
    Photo o|--o{ Milestone : documenta
    Product o|--o{ GalleryItem : vincula
    ApplicationUser ||--o{ Operation : solicita
    Operation ||--o| StockBatch : identifica
    Revision ||--o{ StockBatch : referencia
    StockBatch ||--o| StockBatch : revierte
    StockBatch ||--|{ StockChange : agrupa
    Product ||--o{ StockChange : registra
```

### Entidades y restricciones

| Entidad | Clave y responsabilidad |
|---|---|
| SiteState | Fila única. Identificadores de revisión pública y borrador activo, ambos inicialmente nulos. Secuencia pública creciente para ordenar cambios y copias de contingencia. |
| Revision | Id, revisión base, autor, fecha UTC, estado y versión de edición. Un borrador compartido entre dispositivos. Tras publicar, su contenido es inmutable. Se conserva qué versión se restauró. |
| Product | Id estable que sobrevive a cambios de nombre, archivo y recuperación. No borrar si existe historial. |
| ProductEntry | Clave (revisionId, productId). Nombre, descripción, categoría, precio final entero en COP, foto opcional, posición y estado editorial incluido o retirado. Ingredientes, alérgenos y opciones dietéticas solo con información revisada. Ausencia de dato significa desconocido. |
| Slot, ProductSlot | Tres códigos estables morning, midday y afternoon. Clave única (revisionId, productId, slot). Clave foránea compuesta a ProductEntry. Al publicar, cada producto incluido debe tener al menos una franja. |
| Availability | Una fila por productId al publicarse por primera vez. Estado available o soldOut y versión propia. La primera publicación exige elección explícita. No reiniciar al restaurar o cambiar de día. |
| WeeklyDay, SpecialDay | Claves (revisionId, weekday) y (revisionId, localDate). Siete días por revisión publicada. Los cortes habituales pertenecen a Revision. SpecialDay registra cierre completo o sustituciones por fecha colombiana. La existencia del registro determina today.isExceptional, sin duplicar la bandera en la base. |
| Photo | Id inmutable, ruta interna generada, formato, dimensiones, tamaño y estado de validación. Solo se exponen derivados autorizados. El texto alternativo se guarda según el uso editorial. |
| GalleryItem | (revisionId, itemId), foto, categoría, orden, destacado, título y descripción opcionales. Si tiene productId, exigir que la ficha esté incluida en la misma revisión para mostrarlo. |
| Milestone, SiteContent, Channel | Hito con id estable, año, título, texto, orden y foto opcional. Contenido por revisión para relato, visión, ubicación y servicios. Canales por tipo con destino verificado y visibilidad. No publicar direcciones .example ni botones vacíos. |
| StockBatch, StockChange | Operación, autor, fecha UTC, revisión pública comprobada y referencia a lote deshecho si existe. Por producto, estado anterior, nuevo y versión resultante. |
| Operation | Id de petición único por autor, tipo, huella del contenido y resultado. Consultable tras una desconexión. No registrar contraseñas, cookies ni tokens. |
| Identity | Usuarios y permisos gestionados por ASP.NET Core Identity. Referenciar al autor por id. Sin registro de clientes. |

Mantener las cinco categorías de la carta y las seis de galería como códigos validados de sus respectivos catálogos. No mezclar categoría con franja. Elegir céntimos o tarifas fraccionarias requeriría revisar el contrato de pesos enteros antes de admitirlos.

## ARQ-01 · Disponibilidad inicial antes de publicar

**Implementación en S7 y publicación en S8.** Guardar initialAvailability en la ficha de la revisión de borrador para cada alta sin Availability. Exigir available o soldOut al crearla. Editar ese valor solo en el borrador mientras no se haya publicado. Excluir la ficha de consultas y lotes operativos. Descartar el borrador descarta esta elección.

Al publicar por primera vez, crear Availability con el valor revisado dentro de la transacción de publicación. Si ya existe, prevalece siempre su estado actual, incluso si se recupera una revisión anterior. No copiar el valor inicial al crear nuevos borradores de fichas publicadas. Rechazar una modificación editorial que intente cambiar existencias reales.

**Aceptación.** Guardar un alta agotada, reiniciar el proceso y reabrir la vista previa. Debe conservar soldOut sin aparecer en público. Forzar un fallo al publicar y comprobar que no se creó disponibilidad parcial. Tras publicar con éxito existe una sola fila agotada en todas las franjas. Reactivar y restaurar la revisión anterior debe conservar la reactivación.

## Reglas de negocio

1. **Publicar.** Clonar la última revisión pública al abrir borrador. En la primera edición partir de un borrador vacío. Guardar sin afectar la vista pública. Revisar diferencias y validar el conjunto completo al publicar. Comparar versión de borrador y revisión base en la misma transacción. Cambiar el puntero público, inicializar disponibilidad solo para altas, registrar operación e incrementar secuencia. Un error revierte todo.
2. **Agotar y deshacer.** Comprobar revisión pública, identificadores únicos, visibilidad y versión de cada disponibilidad. Guardar el lote completo con historial o devolver conflicto sin cambios parciales. Al deshacer, verificar que todas las filas conservan las versiones resultantes y que las fichas siguen publicadas. Registrar otro lote. Una publicación editorial concurrente obliga a revisar el lote, pero agotar nunca invalida ni publica un borrador.
3. **Retirar y restaurar.** Retirar modifica el borrador. Solo tras publicación se ocultan ficha y fotos vinculadas. La disponibilidad existente se conserva. Restaurar copia una revisión anterior a un borrador nuevo, requiere revisión y publicación explícita y no pisa un borrador existente. Mostrar en la comparación cualquier ficha que vaya a reaparecer.
4. **Concurrencia.** Usar versiones enteras administradas en C# como tokens de concurrencia, incrementadas y verificadas en cada escritura. El proveedor SQLite no genera rowversion. Un conflicto en SaveChanges revierte el lote. [Limitaciones del proveedor](https://learn.microsoft.com/en-us/ef/core/providers/sqlite/limitations) y [concurrencia en EF Core](https://learn.microsoft.com/en-us/ef/core/saving/concurrency).

### Horario de Colombia

Usar un reloj inyectable y America/Bogota. Exponer HH:mm y almacenar minutos locales. Apertura inclusiva y cierre exclusivo. Resolver la excepción de la fecha antes de la semana. Cierre completo excluye cualquier otro campo horario. En un día abierto se pueden sustituir solo los cortes. Abrir en lunes exige el par apertura y cierre. Validar que ambos pares estén ordenados una vez resueltos los valores heredados. Los cortes pueden quedar fuera de una jornada acortada. El cierre siempre prevalece.

Recibir las excepciones como lista y rechazar fechas imposibles o repetidas antes de convertirlas en mapa. También rechazar horas incompletas, 24:00 y jornadas que crucen medianoche. Preservar la publicación anterior. No hay excepciones reales aprobadas para cargar. Los casos de [S6 T2](SPRINT-06.md) serán la referencia para las pruebas de C#.

## ARQ-03 · Lecturas públicas consistentes

**Implementación en S8, consumo en S9 y extensión a galería y sitio en S10.** Usar una transacción de lectura breve en una misma conexión SQLite. Leer dentro de ella la revisión activa, sequence, fichas visibles, franjas, disponibilidad y referencias de archivos. Capturar una sola hora de evaluación para el servicio. Materializar la respuesta antes de cerrar la transacción, sin consultas diferidas durante la serialización. Consultar el [aislamiento de SQLite](https://sqlite.org/isolation.html).

En la escritura, contenido, estados operativos afectados, revisión activa y avance de sequence se confirman juntos. Un lote de stock incrementa sequence aunque conserve revisionId. La copia de contingencia se genera desde una lectura consistente con su propia secuencia. Entre peticiones HTTP separadas pueden ocurrir cambios. Ver el [contrato de lectura](API-CONTRACTS.md).

**Aceptación.** Con dos conexiones, intercalar publicación y consulta, y después intercalar un lote de dos productos y consulta. Admitir el estado anterior o el siguiente completo. Nunca mezclar precios y versión, ni dos estados parciales. Tras un rollback la secuencia no avanza. Ejecutar también el caso de retirar un producto con foto vinculada.

## ARQ-06 · Retención y eliminación

**Implementación en S8 para versiones y operaciones, S10 para archivos y S11 para respaldos.** S8-T06-A fija la retención de operaciones y lotes. Las demás ventanas siguen sujetas a validar coste y obligaciones antes de activar la purga. Medir antigüedad en UTC. La limpieza diaria será repetible y registrará cantidades y fallos, sin datos sensibles.

| Recurso | Regla propuesta |
|---|---|
| Revisiones | Conservar siempre la vigente, el borrador activo y su base. Conservar además las diez publicaciones más recientes y todas las de los últimos 90 días. Solo purgar si se cumplen ambas condiciones de antigüedad y posición y no quedan referencias necesarias. |
| Fotos y derivados | Conservar mientras los necesiten una revisión retenida, un borrador, una operación recuperable o una copia pública en uso. Tras siete días consecutivos sin referencias, verificar de nuevo antes de eliminar. Reiniciar el plazo si se vuelven a vincular. |
| Idempotencia | Conservar únicamente éxitos por autor y operationId durante siete días exactos desde la confirmación UTC. Al vencer, el resultado deja de ser recuperable aunque la limpieza aún no haya pasado. Retirar el contenido sin liberar la clave. Conservar indefinidamente la marca mínima con autor, operationId, vencimiento y fecha de retirada. No purgar operaciones en curso. |
| Historial comercial | Conservar lotes, cambios y sus referencias sin purga automática. El vencimiento del resultado no borra el lote ni habilita la eliminación de su revisión, autor o productos. |
| Respaldos | Verificar en S11 una propuesta de 30 copias diarias externas cifradas. Conservar base y archivos coherentes en cada conjunto. No borrar el último conjunto recuperable ante un fallo de respaldo. |

**Coste acumulativo.** Cada éxito agrega una clave permanente y cada lote agrega una cabecera y una fila por producto. El número de marcas y cambios crece con el total histórico, incluso si el volumen diario es estable. El índice de vencimiento excluye las marcas. Las referencias también pueden prolongar la retención de revisiones y fotos. Medir recuentos, resultados pendientes de retirada, tamaño de base, WAL, respaldos y espacio libre antes de dimensionar el despliegue. Eliminar el cuerpo no garantiza reducir el archivo físico. No se ha autorizado una purga de claves ni de lotes.

En S8-T06-B la consulta interna devuelve 404 desde el segundo exacto de vencimiento. El intento de reutilizar la clave devuelve 409 operation_conflict, incluso después de retirar el resultado. Conciliar el estado actual y confirmar una intención nueva con otra clave. El acceso al resultado requiere el autor, una sesión vigente y el permiso del comando. La ruta de recuperación solo se ha registrado en el host de pruebas.

[OperationCleanup](../Backend/Features/Operations/OperationCleanup.cs) ejecuta al arrancar y después de cada día una sentencia autónoma sobre el índice parcial, con un máximo de 100 filas y espera SQLite de un segundo. Desde T06-C cada pasada dispone de tres segundos de presupuesto monotónico. Se reserva margen para adquirir el bloqueo y se comprueba el tiempo antes del UPDATE y antes del commit. Si se agota, se revierte el lote. Es un límite cooperativo, sin garantía de interrumpir una llamada nativa o una espera de disco ya iniciada. Cuando completa el lote, programa otra pasada cinco minutos después, sin mantener la conexión ni bloquear al escritor durante el intervalo. Ante almacenamiento ausente o incompatible, no crea una base ni modifica su esquema. El vencimiento lógico es independiente de la retirada física. Puede quedar contenido vencido en disco hasta que se complete la limpieza. No se garantiza borrado físico de WAL, páginas libres ni copias de respaldo.

**Aceptación.** Con reloj controlado, comprobar los límites antes y después del vencimiento, incluidos borrador y foto compartida. Repetir la limpieza sin pérdidas adicionales, reutilizar una foto antes del vencimiento y restaurar la publicación retenida más antigua. Repetir una operación dentro del plazo no duplica su efecto. Tras vencer, el editor consulta el estado y no reenvía la petición automáticamente.

## Archivos, recuperación y migraciones

- Validar formato real, tamaño y dimensiones antes de aceptar un archivo. Validar en S7 los límites de ARQ-08 con fotos de muestra. Guardar fotos fuera del directorio desplegable y de la raíz pública. Sustituir creando un archivo nuevo y cambiando la referencia en el borrador. No eliminar archivos usados por revisiones recuperables.
- Preparar derivados antes de publicar. Si falla la escritura de la base, la referencia pública anterior permanece válida. Limpiar huérfanos solo tras comprobar referencias y política de conservación.
- Tras cada publicación o lote, regenerar la copia pública con secuencia, marca de tiempo y solo datos visibles. Reemplazo atómico sin permitir que una generación antigua sustituya a una más reciente. Si falla, conservar la última válida, informar y reintentar. Una copia atrasada puede conservar productos retirados.
- Antes de migrar, probar la migración en una copia y respaldar la base de forma consistente junto con archivos relacionados y claves operativas protegidas. Restaurar en entorno aislado y verificar revisión, disponibilidades y fotos. La copia pública no recupera el editor. Ratificar los plazos de ARQ-06 y definir tiempos de recuperación y presupuesto con Daniel antes del despliegue.

## Modelo relacional de T06-B

El [contexto](../Backend/Data/BakedWithLoveDbContext.cs) aplica configuraciones explícitas. Este es el alcance definitivo de A/B. El diagrama anterior incluye también la previsión de S8 y S10. No se implementan en este bloque lotes, operaciones, galería, contenido institucional ni Identity.

| Tabla | Clave primaria y restricciones | Claves foráneas y eliminación |
|---|---|---|
| SiteState | Id entero sin autogeneración, CHECK Id = 1 y semilla técnica única. Sequence entero no negativo y token. Punteros distintos si ambos tienen valor. | PublishedRevisionId y DraftRevisionId a Revisions, ambas NO ACTION. |
| Revisions | Id GUID. Autor obligatorio, fecha de publicación nula en borrador y nunca anterior a creación. DraftVersion entero no negativo y token. PublishedAtUtc también token. Cortes enteros ordenados entre 0 y 1439. | BaseRevisionId y RestoredFromId opcionales a Revisions, sin autorreferencia directa, NO ACTION. AuthorId sigue sin FK en la base de T06. AddAdministrativeIdentity incorpora la FK a AspNetUsers.Id con NO ACTION. |
| Products | Id GUID estable distinto de vacío. | Sin padre. La existencia de fichas o disponibilidad impide borrarlo. |
| ProductEntries | (RevisionId, ProductId). Posición entera no negativa, categoría y visibilidad enumeradas, precio en COP entero no negativo o nulo. InitialAvailability y datos dietéticos opcionales. | RevisionId CASCADE, ProductId RESTRICT y PhotoId opcional NO ACTION. |
| ProductSlots | (RevisionId, ProductId, Slot). | Par (RevisionId, ProductId) a ProductEntries CASCADE. Slot a Slots.Code RESTRICT. |
| Slots | Code limitado a Morning, Midday y Afternoon. Tres filas de referencia sin productos. | Sin padre. |
| Availabilities | ProductId es PK y FK. Status enumerado, StockVersion entero no negativo y token propio. | Products RESTRICT. Ausente hasta la primera publicación. |
| WeeklyDays | (RevisionId, Weekday), día 0–6. Apertura y cierre nulos juntos o minutos enteros ordenados dentro de la jornada. | Revisions CASCADE. |
| SpecialDays | (RevisionId, LocalDate), fecha ISO válida. Horas como en WeeklyDays. Cierre sin horas o modificación explícita con cortes válidos. | Revisions CASCADE. |
| Photos | Id GUID. StorageKey único y no vacío, formato no vacío, tamaño y dimensiones positivos, Validated booleano. | Sin padre. Se comparte por referencia. El contenido del archivo no se guarda en SQLite. |

CASCADE elimina únicamente partes propiedad de la revisión o ficha al descartar un borrador desvinculado. RESTRICT impide eliminar identidades compartidas mientras tengan dependientes. En las FK opcionales ClientNoAction genera NO ACTION y evita que EF limpie las referencias rastreadas antes del DELETE. Ninguna relación usa SET NULL. El servicio retira expresamente el puntero al borrador dentro de la transacción antes de descartarlo o sellarlo.

### Separación del dominio

- [Catálogo](../Backend/Data/Configurations/CatalogConfiguration.cs). Availability se configura directamente con su constructor privado para EF. Product y Slot representan claves estables sin equivalente como entidades independientes en el dominio. ProductSlot normaliza el FrozenSet por revisión. ProductEntryRow agrupa la ficha y sus datos editoriales porque ProductEntry no expone clave de revisión, orden, estado editorial ni disponibilidad inicial. Photo guarda metadatos compartidos, distintos del texto alternativo de cada uso.
- [Calendario](../Backend/Data/Configurations/ScheduleConfiguration.cs). WeeklyDay y SpecialDay se reutilizan con RevisionId como propiedad sombra y conversión de HH:mm a minutos. BusinessSchedule es el evaluador, no otra tabla. La semana completa, los cortes heredados y la validación de publicación siguen en el dominio.
- [Revisiones](../Backend/Data/Configurations/RevisionConfiguration.cs). Una sola fila Revision representa las dos fases de MenuDraft y MenuRevision. Su estado se deriva de PublishedAtUtc. SiteState coordina las referencias activas y Sequence. Los diccionarios de edición y las instantáneas en memoria no se serializan como columnas.

En T06-C, [RevisionMapping](../Backend/Data/RevisionMapping.cs) conserva Id, BaseRevisionId, RestoredFromId y DraftVersion sin repetir Save ni Prepare. Reconstruye las fichas por posición, agrupa franjas dentro de la revisión y valida la disponibilidad inicial según la existencia de la fila operativa. StockVersion permanece en Availability. La revisión publicada vuelve a validar las fichas incluidas y queda como colección de solo lectura. Las fechas de auditoría conservan DateTimeKind.Utc al materializarse.

BusinessSchedule conserva también las reglas originales. Persistir únicamente el horario resuelto convertiría horas heredadas en sustituciones explícitas. La semana se lee por día y las excepciones por fecha. Los productos y fotos referenciados deben existir o estar preparados en el contexto. Las lecturas por varias consultas requieren la transacción de ARQ-03 al integrar la API.

### Índices adicionales a las claves

Se desactivó la convención de índices automáticos de FK en este contexto. Revisar las nuevas relaciones de futuros módulos al incorporarlas. Las claves compuestas ya permiten buscar por revisión y por ficha. Los dos punteros de la fila única no requieren índices.

| Índices | Uso |
|---|---|
| Revisions.DraftKey único parcial | Columna calculada 1 para borrador y NULL para publicada. Impide dos borradores aunque ninguno tenga puntero. |
| Revisions.PublishedAtUtc parcial | Historial y revisión de antigüedad, omitiendo el borrador. |
| Revisions.BaseRevisionId y RestoredFromId | Localizar referencias antes de retirar una versión de origen. |
| ProductEntries.ProductId y PhotoId parcial no nulo | Buscar historial por identidad y verificar referencias de fotos. |
| ProductSlots (Slot, RevisionId) | Selección por franja y revisión sin recorrer todas las asignaciones. |
| Photos.StorageKey único | Evitar dos registros para el mismo objeto almacenado. |

T06-F comprobó los planes con EXPLAIN QUERY PLAN sobre el esquema migrado sin estadísticas comerciales. La búsqueda por franja utilizó el índice de ProductSlots. Con franja y revisión, SQLite eligió la clave primaria por RevisionId y filtró la franja. Repetir la medición en S8 con las consultas de EF y datos representativos antes de cambiar índices.

### Identity y autoría en T07-A

[ApplicationUser](../Backend/Features/Authentication/ApplicationUser.cs) amplía IdentityUser con IsActive, inicialmente falso, y CreatedAtUtc en UTC. La [configuración](../Backend/Data/Configurations/IdentityConfiguration.cs) conserva la clave string de Identity. Revisions.AuthorId y AspNetUsers.Id se mapean a TEXT. La FK requerida usa ClientNoAction en EF y NO ACTION en SQLite para impedir que un borrado elimine revisiones o anule el autor. La compatibilidad de tipos no garantiza que existan los autores históricos. El avance rechaza autores sin cuenta antes de reconstruir Revisions. En T06 con revisiones se requiere una conciliación previa que sigue pendiente de validación operativa.

| Tabla | Índice | Motivo |
|---|---|---|
| AspNetUsers | UserNameIndex único en NormalizedUserName y EmailIndex no único en NormalizedEmail | Identity aporta ambos. La identificación se hará por nombre. |
| AspNetUserClaims | UserId explícito | Consultar los permisos de una cuenta. |
| AspNetUserLogins | UserId explícito | La PK comienza por LoginProvider y no cubre la búsqueda por usuario. |
| AspNetUserTokens | PK de UserId, LoginProvider y Name | El primer campo cubre UserId. No se añade un índice redundante. |
| Revisions | AuthorId explícito | Consultar autoría y comprobar referencias al usuario. |

La [validación física de T07-B](SPRINT-07.md#t07-b3--validación-física-en-sqlite) comprobó los cinco índices adicionales, la FK de autoría y la conservación de datos con autores sintéticos. La reversión confirmada elimina la información administrativa. Las tablas del almacén no habilitan por sí mismas inicios de sesión externos ni recuperación.

### Protección del esquema

El [DDL complementario](../Backend/Data/Configurations/SchemaGuards.cs) incluye 20 disparadores BEFORE. Protegen la fila de estado contra reemplazo, borrado, retroceso de secuencia y referencias de tipo equivocado. Bloquean cambios, sustituciones y borrados de revisiones selladas, escrituras sobre sus cuatro tablas hijas y cambios de fotos publicadas. Los controles se aplican también al SQL directo. Una actualización de disponibilidad sigue siendo independiente.

La [migración inicial](../Backend/Data/Migrations/20261215013445_InitialCatalogPersistence.cs) conserva una copia fija de las 20 protecciones. Up las instala tras las semillas técnicas y Down las elimina antes de las tablas. Desde T06-F las pruebas de esquema aplican las migraciones. La coincidencia del snapshot no demuestra que el SQL manual siga instalado. Si una migración reconstruye tablas, reinstalar sus disparadores y comprobar restricciones, índices y datos al actualizar una copia y al crear una base nueva. Mantener intactas las migraciones históricas y revisar la versión esperada por [la sonda](../Backend/Data/StorageReadiness.cs).

La protección actual bloquea también la purga de publicaciones antiguas. Una cadena de revisiones base y restauraciones puede impedir liberar el historial. Los plazos de revisiones de ARQ-06 siguen siendo propuestas. En S8 habrá que conservar las referencias necesarias y diseñar una purga controlada que mantenga protegidas las revisiones activas.

### PER-05 · Incremento atómico

T06-E incorpora [IncrementPublicSequence](../Backend/Data/PublicSequence.cs). Desde S8-T06-C [OperationJournal](../Backend/Features/Operations/OperationJournal.cs) reserva la escritura antes de autorizar, consultar el registro idempotente y comparar las versiones. Calcula la secuencia prevista bajo esa reserva para construir el resultado y las referencias del lote. Guarda los cambios y el registro dentro de una misma transacción. Después ejecuta una sola vez por publicación, lote o reversión la siguiente operación y verifica el valor devuelto antes de confirmar en la misma conexión y transacción. Las ediciones privadas y los reintentos no incrementan la secuencia.

**Sellado de S8-T03-B.** Tras validar y preparar, el journal guarda tres veces antes de incrementar la secuencia. El primer guardado materializa las altas de Availability, aplica a las fichas del borrador la limpieza de InitialAvailability y deja DraftRevisionId en null. El segundo establece AuthorId del publicador y PublishedAtUtc en la misma Revision, conservando Id, DraftVersion, BaseRevisionId y RestoredFromId. El tercero mueve PublishedRevisionId y guarda el recibo con la secuencia prevista. Los triggers exigen que la revisión ya no esté vinculada como borrador al sellarla y que esté sellada al hacerla pública. Solo después del incremento comprobado y de verificar el vencimiento se confirma la transacción. Un fallo revierte también los guardados previos.

La preparación consulta las existencias actuales sin rastrearlas para modificación. Se conservan su estado y StockVersion. Si una supuesta alta tiene una ficha publicada anterior, la operación se detiene para evitar reconstruir existencias históricas ausentes como si fueran nuevas.

```sql
UPDATE SiteState
SET Sequence = Sequence + 1
WHERE Id = 1 AND Sequence < 9223372036854775807
RETURNING Sequence;
```

La clave única limita el resultado a una fila. El método exige transacción, rechaza cambios pendientes de SiteState y falla si falta la fila o se agota Int64. Consume el valor y recarga el estado rastreado, incluido el token original. El llamador registrará el resultado idempotente antes de confirmar. Ante cualquier fallo debe revertir y descartar el contexto. Las ediciones privadas y las repeticiones ya confirmadas omiten el incremento.

Para lecturas públicas con varias consultas, abrir una transacción diferida de SQLite, asociarla a EF con UseTransaction y leer primero la secuencia. Leer el resto en la misma instantánea y cerrar la transacción antes de enviar la respuesta. [Pruebas de T06-E](../Backend.Tests/Data/PublicSequenceTests.cs) con WAL y conexiones independientes.

## Sesiones administrativas T07-E2.1

La migración [AddAdministrativeSessions](../Backend/Data/Migrations/20261219003742_AddAdministrativeSessions.cs) incorpora la tabla que E2.2 utiliza para guardar una fila por inicio de sesión. Id es la PK de texto con 64 caracteres hexadecimales en minúscula. RandomNumberGenerator genera los 256 bits aleatorios y la base comprueba el formato. UserId es una FK obligatoria a AspNetUsers.Id con borrado en cascada. Hay índices explícitos por UserId y ExpiresAtUtc.

CreatedAtUtc y ExpiresAtUtc son segundos Unix enteros obligatorios, con vencimiento posterior a la creación. RevokedAtUtc admite NULL o un entero desde la creación. Conservar la revocación hasta el vencimiento original, salvo eliminación de la cuenta. La tabla no almacena cookies, contraseñas, sellos, huellas de dispositivos ni tokens antiforgery.

[AdministrativeSessionCleanup](../Backend/Data/AdministrativeSessionCleanup.cs) se ejecuta en segundo plano al arrancar y 24 horas después de cada pasada. Abre únicamente un archivo existente en WAL, sin migrar. Usa un corte UTC fijo y borra solo filas con ExpiresAtUtc menor o igual al corte. Cada DELETE indexado confirma hasta 100 filas de forma independiente. Entre lotes espera 50 ms. Detiene la pasada después de diez lotes o al cumplirse cinco segundos antes de iniciar otro lote. El límite permite terminar la sentencia en curso. La espera por bloqueo es de un segundo. Ante contención o error de almacenamiento aplaza el resto hasta la siguiente pasada y registra un aviso sin datos sensibles. Puede quedar trabajo pendiente si se acumulan más de mil vencimientos por pasada.

**Down destructivo.** Elimina sesiones y revocaciones. Reaplicar crea una tabla vacía. Antes de una reversión o recuperación, cerrar el acceso administrativo y respaldar los datos. Antes de reabrir, verificar el esquema y la versión, reconciliar cuentas y permisos, eliminar las sesiones restauradas, renovar los sellos de todas las cuentas y probar que se rechazan los tickets anteriores. Si falta evidencia, mantener el bloqueo. Ensayo operativo pendiente de S11.

## Recuperación administrativa T07-G2

Se reutiliza la PK de `AspNetUserTokens` con el Id del titular, proveedor `BakedWithLove.Recovery.v1` y propósito `ResetPassword`. Una fila por cuenta, sin cambios de esquema. La emisión sustituye el valor y reinicia el contador en la misma transacción. Los demás proveedores permanecen intactos.

`RandomNumberGenerator` produce 16 bytes independientes (128 bits de entropía). Base64URL sin relleno conserva los 128 bits en 22 caracteres ASCII, sin espacios ni normalización. Se compara la huella SHA-256 de la cadena exacta mediante `FixedTimeEquals`. La alta entropía permite usar una huella rápida para este secreto aleatorio. Las contraseñas mantienen el hash específico de Identity.

`Value` contiene un JSON protegido por Data Protection con la huella, instante UTC de emisión y fallos. La protección separa aplicación, proveedor, propósito, Id y sello vigente. No se almacena el código original, ni siquiera cifrado. Fallan las filas manipuladas, de otra cuenta o de un sello anterior. Un sello obsoleto deja una fila inutilizable que puede sustituirse o revocarse.

Edad válida desde cero hasta menos de 900 segundos. Se comprueba otra vez antes de confirmar el consumo. Un intento con código erróneo incrementa el contador del código vigente sin extender su plazo. El quinto lo elimina. Una contraseña rechazada con código correcto revierte la operación. Al detectar caducidad se elimina la fila. No se necesita una tarea de limpieza para imponer el vencimiento.

**Restauración operativa pendiente de S11.** Una instantánea antigua válida puede recuperar la fila y su sello, incluso con el anillo correcto. El [ensayo sintético de G3](../Backend.Tests/Authentication/RestoredRecoveryTests.cs) mantiene cerrado el acceso privado, invalida las recuperaciones restauradas, concilia permisos, renueva sellos y retira las sesiones. Comprueba código, cookie y contraseña anteriores. La protección criptográfica por sí sola no detecta una reversión íntegra. Repetir el procedimiento en el entorno definitivo antes de autorizar la reapertura.

## Persistencia comercial de S8-T06-A

La [cuarta migración](../Backend/Data/Migrations/20261221011527_AddCommercialOperations.cs) incorpora las [entidades](../Backend/Data/Entities/CommercialRows.cs) y su [configuración](../Backend/Data/Configurations/CommercialConfiguration.cs). Las seis FK usan NO ACTION. La FK compuesta del lote a la operación conserva también la autoría. Las fechas comerciales de estas tablas son segundos Unix UTC.

| Tabla | Identidad e integridad | Índices explícitos |
|---|---|---|
| Operations | PK (AuthorId, OperationId), FK a AspNetUsers. GUID no vacío en representación canónica del proveedor. Tipo no vacío, versión de normalización positiva y huella SHA-256 de 32 bytes para el resultado conservado. HTTP 200 o 201 requiere objeto JSON válido. HTTP 204 exige NULL SQL. | ExpiresAtUtc parcial para filas con resultado conservado. |
| StockBatches | PK Id, FK a Operations, Revisions y lote revertido opcional. Sin autorreversión directa. Secuencia positiva. | Únicos por (AuthorId, OperationId), Sequence y ReversesBatchId no nulo. Búsqueda por (AuthorId, CreatedAtUtc) y RevisionId. |
| StockChanges | PK (BatchId, ProductId), FK a StockBatches y Products. Estados Available o SoldOut y versión resultante positiva. | Único por (ProductId, ResultingVersion). |

El vencimiento se fija a 604800 segundos de la confirmación. La marca conserva la PK, ExpiresAtUtc y ClearedAtUtc mayor o igual al vencimiento. Los demás campos quedan nulos. Un 204 vigente conserva su estado HTTP y huella. Las restricciones validan la forma de la fila y las relaciones entre fechas declaradas. T06-B comprueba el reloj y la huella en los reintentos. La conservación del historial requiere además limitar las escrituras directas. No utilizar reemplazo de filas para resolver colisiones. La FK a revisión acredita existencia. Su condición de publicada, la pertenencia de productos y la integridad del lote completo se validan en la transacción comercial con la evidencia disponible.

**Límite histórico de T05-C.** La limpieza del recibo elimina también la huella y el resultado con la lista de productos. La marca permanente por sí sola no demuestra la composición original completa del lote ni permite descartar toda eliminación histórica parcial. Las filas restantes permiten comprobar estados, versiones, relaciones y fechas, pero no sustituyen esa evidencia perdida. El escritor rechaza inconsistencias detectables sin reparar ni reconstruir el historial. El vencimiento, con o sin limpieza, no impide por sí mismo una compensación.

**Restauración histórica.** Restaurar contenido editorial exige crear un borrador nuevo desde una revisión retenida, comparar con la publicación vigente y preservar Availability. T06 no implementa ese flujo. Las referencias de lotes y las cadenas de revisiones pueden impedir reducir el historial al plazo orientativo de ARQ-06. Una copia física antigua, en cambio, puede perder operaciones y marcas posteriores al respaldo o recuperar resultados ya retirados. La ausencia de una clave tras restaurar no acredita que su efecto nunca se confirmó. En S11 conciliar los efectos y versiones, revisar el reloj UTC y la retirada pendiente, invalidar sesiones restauradas y validar los respaldos antes de reabrir. El crecimiento acumulado y los tiempos de recuperación siguen sin medirse en el entorno final.

**Reversión operativa destructiva.** Down elimina cambios, lotes y operaciones, incluidas las marcas. Reaplicar solo recrea estructuras vacías. Perder esas claves expone a duplicar efectos ya confirmados. Antes de revertir, cerrar escrituras y reintentos, respaldar de forma consistente base, archivos y claves protegidas, y ensayar restauración aislada con versión compatible. Verificar integridad, FK, migraciones, triggers, sesiones, permisos y conciliación de operaciones, versiones y secuencia. Si no se puede reconstruir el historial o descartar duplicados, mantener bloqueada la reapertura comercial. Aplican además las medidas de recuperación de sesiones y sellos de S7.
