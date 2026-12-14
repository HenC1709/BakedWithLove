# Diseño de datos aprobado · Sprint 6, tarea 6

Diseño para S7–S10. Aún no hay tablas, migraciones, usuarios ni datos comerciales en el backend. Las 13 fichas de muestra y sus precios ilustrativos no se importarán a producción. Ver [operaciones acordadas](GESTION-CARTA.md) y [contratos](API-CONTRACTS.md).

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

**Implementación en S8 para versiones y operaciones, S10 para archivos y S11 para respaldos.** Valores iniciales de diseño para dimensionar el MVP, sujetos a validar coste y obligaciones antes de activar la purga. Medir antigüedad en UTC. La limpieza diaria será repetible y registrará cantidades y fallos, sin datos sensibles.

| Recurso | Regla propuesta |
|---|---|
| Revisiones | Conservar siempre la vigente, el borrador activo y su base. Conservar además las diez publicaciones más recientes y todas las de los últimos 90 días. Solo purgar si se cumplen ambas condiciones de antigüedad y posición y no quedan referencias necesarias. |
| Fotos y derivados | Conservar mientras los necesiten una revisión retenida, un borrador, una operación recuperable o una copia pública en uso. Tras siete días consecutivos sin referencias, verificar de nuevo antes de eliminar. Reiniciar el plazo si se vuelven a vincular. |
| Idempotencia | Conservar por autor y operationId los resultados finales durante siete días desde la confirmación, sin purgar operaciones en curso. Fuera de esa ventana exigir conciliación con el estado actual antes de una nueva confirmación. El historial de lotes no se borra al vencer la idempotencia. |
| Respaldos | Verificar en S11 una propuesta de 30 copias diarias externas cifradas. Conservar base y archivos coherentes en cada conjunto. No borrar el último conjunto recuperable ante un fallo de respaldo. |

**Aceptación.** Con reloj controlado, comprobar los límites antes y después del vencimiento, incluidos borrador y foto compartida. Repetir la limpieza sin pérdidas adicionales, reutilizar una foto antes del vencimiento y restaurar la publicación retenida más antigua. Repetir una operación dentro del plazo no duplica su efecto. Tras vencer, el editor consulta el estado y no reenvía la petición automáticamente.

## Archivos, recuperación y migraciones

- Validar formato real, tamaño y dimensiones antes de aceptar un archivo. Validar en S7 los límites de ARQ-08 con fotos de muestra. Guardar fotos fuera del directorio desplegable y de la raíz pública. Sustituir creando un archivo nuevo y cambiando la referencia en el borrador. No eliminar archivos usados por revisiones recuperables.
- Preparar derivados antes de publicar. Si falla la escritura de la base, la referencia pública anterior permanece válida. Limpiar huérfanos solo tras comprobar referencias y política de conservación.
- Tras cada publicación o lote, regenerar la copia pública con secuencia, marca de tiempo y solo datos visibles. Reemplazo atómico sin permitir que una generación antigua sustituya a una más reciente. Si falla, conservar la última válida, informar y reintentar. Una copia atrasada puede conservar productos retirados.
- Antes de migrar, probar la migración en una copia y respaldar la base de forma consistente junto con archivos relacionados y claves operativas protegidas. Restaurar en entorno aislado y verificar revisión, disponibilidades y fotos. La copia pública no recupera el editor. Ratificar los plazos de ARQ-06 y definir tiempos de recuperación y presupuesto con Daniel antes del despliegue.
