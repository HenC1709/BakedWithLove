# Datos de intercambio · S7-T02

Complemento del [catálogo de rutas](API-CONTRACTS.md) y del [modelo](MODELO-DATOS.md). Define nombres JSON y reglas para futuras pruebas. Los ejemplos son sintéticos. Los identificadores son cadenas opacas, las versiones y sequence son enteros no negativos. Los identificadores de recursos los genera el servidor. El cliente genera un UUID por operationId y lo conserva al reintentar. La clave pertenece al autor y abarca todos sus tipos de operación. El servidor calcula la huella sobre el tipo, recurso y contenido validado con las versiones esperadas. El orden editorial es significativo. Ver [normalización V1](SPRINT-08.md#contrato-de-integración). Las listas sin elementos se devuelven como arrays vacíos.

## Lectura pública

Toda consulta JSON pública de contenido devuelve revisionId, sequence y asOf en UTC junto con los campos siguientes. La revisión identifica el contenido publicado. La secuencia ordena publicaciones y cambios de existencias. Con la misma secuencia prevalece el asOf más reciente al refrescar el servicio. Sin publicación válida se devuelve 503 publication_unavailable. Con publicación válida y selección vacía se devuelve 200.

| Respuesta | Origen y forma |
|---|---|
| menu | SiteState y Revision aportan la versión. service resuelve la jornada. categories contiene pares id y name de las categorías presentes en la selección, en el orden del catálogo. Si no hay coincidencias, categories y products son arrays vacíos. products contiene las fichas incluidas en orden editorial, sin duplicarlas por franja. |
| products[] | Product.id, ProductEntry y ProductSlot aportan id, name, description, category, priceCop, slots y photo. Availability aporta availability. El ejemplo completo figura en el catálogo de rutas. |
| gallery | items ordenados por featured primero y posición después. Cada GalleryItem contiene id, photo, category, featured y, si existen, title, description y productId. Omitir enlaces a productos retirados ocultando la entrada vinculada. |
| site | SiteContent aporta story y vision2030 como texto, location como texto confirmado o null, y services como lista de textos. milestones conserva el orden editorial de los hitos. channels incluye solo canales habilitados y verificados. |

- category de producto usa breakfast, morningDesserts, lunch, afternoonDesserts o drinks. slots es un conjunto no vacío de morning, midday y afternoon. priceCop es un entero final con impuestos incluidos. Sin precio confirmado se puede guardar un borrador incompleto, pero falla la publicación. ingredients y allergens son textos opcionales. vegetarian y vegan son booleanos opcionales. Omitir lo desconocido.
- category de galería usa dishes, drinks, facilities, preparation, team o events, en el orden del [catálogo de etiquetas](../Frontend/src/data/gallery.ts). Cada photo contiene id, alt, thumbnailUrl y fullUrl. Los tamaños permitidos en las rutas son thumbnail y full. El producto o hito sin foto devuelve photo nula. La galería exige foto. La URL pública solo sirve derivados vinculados a contenido visible.
- Milestone contiene id, year entero, title, text y photo. Channel público contiene type, label y href. El editor conserva visible y el destino privado aunque se oculte. Los canales no confirmados nunca generan enlaces públicos. La semana se consulta en menu.

### Jornada habitual y excepciones

PUT /api/admin/draft/schedule recibe operationId, draftId, draftVersion, weeklyHours, middayStarts, afternoonStarts y exceptions en la raíz. Reemplaza el horario completo. Cada día semanal tiene weekday único de 0 a 6 y el par opens y closes, ambos nulos si cierra. Cada excepción identifica localDate en America/Bogota y closed. Con closed verdadero se prohíben las horas. Con false se exige al menos un cambio. El par de apertura se envía completo o se hereda. Un día normalmente cerrado exige ambas horas para abrir. Se puede sustituir cada corte por separado. Validar ambos intervalos tras resolver la herencia. Una jornada corta puede terminar antes de un corte.

Fragmento de prueba de exceptions, sin fechas comerciales aprobadas.

```json
[
  { "localDate": "2026-12-14", "closed": false, "opens": "09:00", "closes": "14:00" },
  { "localDate": "2026-12-15", "closed": true },
  { "localDate": "2026-12-16", "closed": false, "afternoonStarts": "16:00" }
]
```

La API resuelve la excepción del día antes de calcular isOpen y activeSlot. today.isExceptional deriva de la presencia de SpecialDay incluso si solo cambia una franja. En cierre completo today devuelve las cuatro horas nulas. Fuera de horas en un día con servicio, conserva las horas efectivas. En ambos casos activeSlot es null. La interfaz indica la fecha y la condición especial junto al horario habitual, sin deducirlas de isOpen. No se publica un motivo interno.

| Instante de Colombia | Resultado esperado con el fragmento |
|---|---|
| Lunes 14, 09:00 | Apertura excepcional, morning. weeklyHours del lunes sigue cerrado. |
| Lunes 14, 14:00 | Cerrado, horario especial aún visible. |
| Martes 15, 10:00 | Cierre excepcional, carta completa consultable. |
| Miércoles 16, 15:30 | Continúa midday, próximo cambio a las 16:00. |
| Jueves 17, 15:00 | afternoon habitual, isExceptional falso. |

Rechazar fechas imposibles, repetidas o contradictorias con 422 invalid_schedule y errors por ruta, por ejemplo exceptions[1].localDate. La escritura fallida conserva el borrador anterior. nextChangeAt es el siguiente instante UTC de apertura, corte aplicable, cierre o medianoche local, el que llegue primero. El reloj no modifica existencias ni selección manual.

## Sesión y mutaciones

En S7 se implementan las cuatro rutas de autenticación. La sesión expone únicamente `userId` y `permissions`. El identificador de sesión, el sello y los códigos de recuperación quedan fuera de los DTO HTTP. El alta y la recuperación se realizan por consola. En S8 están habilitadas las operaciones de carta, horario y disponibilidad. Galería, sitio y entrega o carga de fotos quedan para S10.

Las rutas relativas se interpretan según [API-CONTRACTS](API-CONTRACTS.md). Las lecturas correctas devuelven 200. Los comandos devuelven 200 con resultado salvo creación (201) o ausencia de cuerpo (204).

| Operación | Entrada y resultado |
|---|---|
| Antifalsificación y sesión | GET antiforgery devuelve requestToken. POST login recibe userName y password, responde 200 con userId y permissions como GET session. POST logout responde 204. Renovar el token al cambiar la identidad. |
| Permisos | edit permite borrador, fotos y vista previa. publish permite historial y publicar la versión revisada. La restauración exige edit y publish en conjunto, también para repetir y recuperar el resultado. La edición posterior del borrador sigue requiriendo solo edit. availability permite consultar, cambiar y deshacer existencias. Consultar una operación exige autor y permiso vigente. Daniel posee los tres inicialmente. |
| Crear borrador | POST draft recibe operationId para creación ordinaria. Para restaurar incluye además sourceRevisionId. Ambos son UUID no vacíos. La fuente se omite en la creación ordinaria. null, campos repetidos o desconocidos devuelven 400 invalid_request. Respuesta 201 con draftId nuevo, draftVersion 0 y baseRevisionId de la publicación vigente (null para el primer borrador). La fuente histórica determina las fichas, franjas y horario completos. La restauración conserva las identidades, existencias e historial de los productos posteriores sin añadirlos al borrador. El sitio público solo cambia tras publicar. |
| Leer y editar | GET draft devuelve esa identificación junto con products y schedule en T02. Se omiten gallery y site hasta S10. Cada modificación exige operationId, draftId y draftVersion. Tras guardar devuelve draftId y la versión incrementada. POST draft/discard recibe únicamente esos tres campos y devuelve 204. Ambas escrituras de T02-B rechazan campos repetidos, desconocidos o ausentes con 400 invalid_request. |
| Producto | GET draft devuelve id, visibility, priceCop (null si está pendiente), photoId, alt y los demás datos editoriales de la ficha. Omite availability y stockVersion. Solo incluye initialAvailability para altas sin existencias operativas. POST /draft/products recibe operationId, draftId, draftVersion, product e initialAvailability. Devuelve además productId y 201. Reemplazo con product para el id de la ruta. Datos editoriales equivalentes a la ficha pública, sustituyendo photo por photoId y alt y sin availability ni id generado. El reemplazo conserva visibility. initialAvailability es obligatorio solo hasta la primera publicación del producto. |
| Visibilidad | PATCH /draft/products/{id}/visibility recibe exactamente operationId, draftId, draftVersion y visibility. Los identificadores son GUID no vacíos, la versión es un entero no negativo y los únicos literales son included y retired. Formato, campos extra o literal inválido devuelven 400 invalid_request. Los intentos de cambiar availability o stockVersion y los cambios redundantes con clave nueva y versión vigente devuelven 422 invalid_product. El éxito devuelve 200 con draftId y draftVersion. Se mantienen 409 draft_conflict y operation_conflict. |
| Validación de product | Incluir name y description con texto, category, priceCop entero no negativo o null explícito y slots sin duplicados. Si hay photoId se exige una foto validada y alt con texto. Omitir alt o usar null si no hay foto. Omitir id y visibility. Enviar initialAvailability en la raíz con available o soldOut solo para fichas nunca publicadas. |
| Galería y sitio (S10) | Reemplazar por la estructura de lectura con referencias photoId y alt, orden del array y canales visibles u ocultos. Conservar los id estables al cambiar fotos. En altas de elementos, omitir id y recuperarlo al leer el borrador. POST photos recibe file y operationId, devuelve 201 con photoId sin modificar la revisión. |
| Revisar y publicar | GET draft/preview devuelve el borrador, sus versiones y changes con path, oldValue y newValue. La ausencia de diferencias se expresa mediante un array vacío. POST publications exige exactamente operationId y draftId (GUID no vacíos), draftVersion (entero no negativo) y baseRevisionId (GUID no vacío o null explícito en la primera publicación). Devuelve 201 con revisionId y sequence. La primera inclusión inicializa Availability, las siguientes conservan su estado operativo. |
| Diferencias | Cada ruta identifica la ficha por id (products[UUID].priceCop), el día por weekday (schedule.weeklyHours[2].opens) o la excepción por fecha (schedule.exceptions[2026-12-25]). Un alta o una eliminación incluye el objeto completo y null en el lado ausente. Un cambio del orden relativo de fichas existentes compara la lista products completa. Sin base, cada ficha y el horario completo se presentan como altas. |
| Condiciones de revisión | products vacío identifica una carta vacía. priceCop null conserva el precio pendiente. initialAvailability es una elección editorial para la primera inclusión. El estado operativo y stockVersion quedan fuera. La vista previa no emite un comprobante ni una autorización de publicación. |
| Historial y operaciones | GET publications devuelve solo items, un array con revisionId, publishedAt UTC y authorId del publicador por elemento. En orden descendente de publishedAt y ascendente de revisionId en caso de empate. Sin publicaciones anteriores devuelve {"items":[]}. GET operations/{id} habilitado en T02-D devuelve 200 con operationId, status del comando y result (null para 204). La repetición del comando devuelve su estado y cuerpo originales, incluido 204 sin cuerpo. En publication.create, solo el autor con publish puede recuperar el 201 original con revisionId y sequence, incluso después de otra publicación. Las claves ausentes, ajenas o vencidas devuelven 404. Reconciliar antes de repetir. |

### Disponibilidad independiente

GET availability devuelve revisionId, sequence e items con productId, name, availability y stockVersion. Cada producto incluido en la revisión pública activa aparece una vez en orden de Position y luego ProductId. Los estados son available y soldOut. La consulta requiere únicamente availability y no devuelve datos del borrador.

POST /api/admin/availability/batches exige operationId y revisionId UUID no vacíos, availability (available o soldOut) e items con productId UUID no vacío y stockVersion entero no negativo. Se rechazan campos desconocidos o repetidos. El cambio individual usa un solo elemento. Reordenar los mismos pares de producto y versión conserva la intención del lote. Una repetición autorizada con recibo vigente devuelve el resultado original antes de reevaluar las versiones. El [ejemplo de lote](API-CONTRACTS.md) muestra una petición y un conflicto. La siguiente respuesta ilustra el caso alternativo de éxito con ambas versiones vigentes y ambos productos previamente disponibles.

```json
{
  "batchId": "a149090c-7978-4ec5-bae2-b8abd7111011",
  "revisionId": "a149090c-7978-4ec5-bae2-b8abd7111007",
  "sequence": 24,
  "items": [
    { "productId": "a149090c-7978-4ec5-bae2-b8abd7111003", "stockVersion": 5, "availability": "soldOut" },
    { "productId": "a149090c-7978-4ec5-bae2-b8abd7111002", "stockVersion": 10, "availability": "soldOut" }
  ]
}
```

POST /api/admin/availability/batches/{id}/undo recibe solo operationId y revisionId, ambos UUID no vacíos. El id de ruta identifica el lote original. T05-C devuelve 201 con la misma estructura que T05-B. batchId identifica la compensación, sequence avanza una vez e items contiene estados restaurados y versiones incrementadas. La publicación y la versión del borrador permanecen intactas. La respuesta no incluye draftVersion.

Tras revalidar sesión y permiso, una repetición equivalente del autor reproduce el resultado vigente antes de evaluar las precondiciones. Cambiar de lote o revisión con la misma clave, o reutilizar una clave vencida, devuelve 409 operation_conflict. La expiración del recibo original no impide deshacer con una clave nueva.

Para una intención nueva rigen los [rechazos del lote](API-CONTRACTS.md#L130). Se exige coincidencia entre la revisión solicitada, la del lote y la publicada (409 revision_conflict). Si falta un producto, dejó de ser elegible o cambió de versión, se rechaza todo con 409 stock_conflict y conflictingProductIds, incluso si recuperó el mismo estado. Un cambio ajeno al lote puede avanzar sequence sin invalidarlo. Un estado incompatible con el resultado histórico a igual versión devuelve 422 invalid_batch.

### Errores comprobables

ProblemDetails incluye status, title y code. El contrato distingue 400 invalid_request (incluye slot desconocido), 400 invalid_csrf, 401 unauthenticated, 403 forbidden, 404 not_found, 409 draft_conflict, revision_conflict, stock_conflict u operation_conflict, 413 photo_too_large, 422 invalid_schedule, invalid_product, invalid_publication, invalid_batch o invalid_photo, 503 publication_unavailable y 503 authentication_unavailable. El lote vacío o con identificadores repetidos devuelve 422. Un intento editorial de cambiar existencias reales devuelve 422 invalid_product. Ningún error parcial incrementa versiones ni secuencia.

En POST /api/auth/login, `429 rate_limited` utiliza ProblemDetails con status, title y code. Leer Retry-After como segundos enteros positivos antes de volver a solicitar el acceso. El valor expresa el tiempo restante redondeado hacia arriba al agotar la ventana o el límite de particiones. Cuando ambas verificaciones están ocupadas, un segundo es una recomendación de reintento, sin reserva de capacidad. El cuerpo omite la IP, la cuenta y los contadores.

En el acceso privado, `503 authentication_unavailable` puede indicar que el servidor no puede autenticar de forma segura o que la infraestructura necesaria para completar la operación está temporalmente indisponible. El panel administrativo no debe cerrar la sesión automáticamente por este código. Conservar la cookie del cliente durante la incidencia y evitar tratar el fallo como credenciales incorrectas. El cuerpo omite detalles del anillo, rutas y excepciones. La falta de una publicación pública válida conserva `503 publication_unavailable`.

**Recuperación de escrituras privadas.** [OperationJournal](../Backend/Features/Operations/OperationJournal.cs#L169) también devuelve `503 authentication_unavailable` ante determinados fallos de persistencia, incluso tras validar la sesión. El código por sí solo no identifica la causa ni confirma el resultado de una escritura. Tras recuperar el servicio, comprobar la sesión, consultar `GET /api/admin/operations/{operationId}` con el mismo autor y los permisos originales y reconciliar el estado. Un 404 no prueba que el cambio fallara. Al reintentar la misma intención, conservar clave y contenido.

Ante 409, volver a consultar el borrador y su versión para `draft_conflict`, la base o publicación vigente para `revision_conflict` y la disponibilidad por producto para `stock_conflict`. Usar `conflictingProductIds` cuando se identifiquen fichas en conflicto. Con `operation_conflict` revisar la intención y la vigencia de la clave antes de tomar otra decisión. Una intención distinta requiere su propio operationId.
