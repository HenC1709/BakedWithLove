# Contratos de la Minimal API · S7-T02

Desde T06-E, [Program.cs](../Backend/Program.cs) registra las [dos comprobaciones operativas](../Backend/Data/StorageReadiness.cs). Las demás operaciones y sus [DTO y reglas de intercambio](API-DTO.md) definen el contrato de desarrollo.

S7 cubre disponibilidad interna y sesión. S8-T01 implementa la consulta pública de carta, horarios y existencias. S8-T02-B incorpora GET y POST /api/admin/draft y POST /api/admin/draft/discard con la infraestructura de T06 y T02-A. S8-T02-C habilita el alta y el reemplazo de fichas y el reemplazo del horario privado. S8-T02-D habilita GET /api/admin/operations/{id}. S8-T03-A habilita GET /api/admin/draft/preview. S8-T03-C habilita POST /api/admin/publications y S8-T04-A incorpora PATCH /api/admin/draft/products/{id}/visibility. S8-T05-A habilita la lectura de disponibilidad y T05-B incorpora POST /api/admin/availability/batches. T05-C permite deshacer el lote completo. S8-T07-A habilita GET /api/admin/publications y T07-B incorpora la restauración en POST /api/admin/draft. S9 conectará React. S10 incorporará fotos, galería y contenido institucional según presupuesto. Las rutas de administración de esta página llevan el prefijo /api/admin.

## ARQ-07 · Vida y disponibilidad

**Implementación en S7 y verificación operativa en S11.** `GET /api/health` devuelve 200 y `{"status":"ok"}` sin abrir SQLite. `GET /api/ready` acepta conexiones locales y responde 404 al resto. Devuelve 200 con `{"status":"ready"}` si puede leer el esquema y usar el volumen de fotos cuando está configurado. Ante fallo o al agotar dos segundos de espera responde 503 con `{"status":"unavailable"}`. Respuestas de disponibilidad sin caché. La ausencia de cuentas o productos es válida. Se exige coincidencia exacta de identificadores de migración, las tablas y columnas mapeadas y un SiteState válido. Un historial anterior, posterior o incompleto devuelve 503. La sonda no aplica migraciones. Excluir esta ruta del proxy público, pues un proxy local se conecta desde loopback.

**Aceptación.** Con dependencias sanas ambas responden 200. Sin acceso a la base o al volumen obligatorio, la vida conserva 200 y la disponibilidad devuelve 503 con respuesta genérica. Recuperar la dependencia restablece 200 sin reiniciar. Al detener el proceso ninguna responde. El despliegue debe apartar una instancia no preparada sin entrar en un bucle de reinicios.

Referencia de [comprobaciones de salud de ASP.NET Core](https://learn.microsoft.com/en-us/aspnet/core/host-and-deploy/health-checks?view=aspnetcore-10.0).

## Lectura pública

Aplicar ARQ-03 del [modelo de datos](MODELO-DATOS.md). Menu, gallery y site devuelven revisionId, sequence y asOf en cada respuesta. React descarta respuestas antiguas. Si recibe revisiones diferentes al combinar secciones, vuelve a consultar las anteriores antes de mostrarlas juntas. Para un mismo revisionId, una secuencia mayor actualiza la disponibilidad de la carta sin invalidar fotos ni textos. La hora de servicio puede cambiar aunque la secuencia sea idéntica.

| Método y ruta | Resultado previsto |
|---|---|
| GET /api/menu | Una ficha por producto publicado, categorías, estado de servicio y horario. Sin filtro incluye todas las franjas aunque esté cerrado. |
| GET /api/menu?slot=midday | Solo productos asignados a la franja solicitada, incluso fuera de servicio. Admitir morning, midday o afternoon. Vacío válido devuelve 200 con products vacío. |
| GET /api/gallery | S10. Fotos públicas ordenadas, destacadas primero. Categorías sin contenido omitidas. Filtrar en React sobre ese conjunto. |
| GET /api/site | S10. Relato, hitos, visión, ubicación, canales públicos y servicios. El horario se obtiene de menu para no duplicar reglas. |
| GET /api/photos/{id}/{size} | S10. Derivado autorizado para una referencia pública. Tamaños de miniatura y ampliación acordados. No aceptar rutas de disco del cliente. |

S8-T01 devuelve `Cache-Control: no-store` en éxito y error de menu. Solo se admite un valor literal de `slot`. Un valor vacío, repetido o inválido devuelve 400 `invalid_request`. Sin publicación válida o si falla el almacenamiento se devuelve 503 `publication_unavailable`. La ruta es independiente de la sesión administrativa. Ver [evidencia local](SPRINT-08.md#implementación-y-validación-local).

La primera consulta de React pedirá la carta completa. Para unas 45 fichas evita una llamada en cada pulsación. La API determina la fecha, la apertura y la franja oficial. El cliente conserva el filtro manual y usa las asignaciones recibidas para presentar los resultados. Al recuperar visibilidad o llegar a nextChangeAt se actualiza el servicio, sin sustituir una elección manual. Revalidar también los datos de inventario periódicamente mientras la carta esté visible. Acordar el intervalo en S9 según el desfase aceptable.

### Ejemplo de respuesta de menu

Ejemplo sintético con un producto. weeklyHours conserva la semana habitual. today indica la jornada efectiva y si hay una excepción. nextChangeAt indica el próximo cambio efectivo de franja, apertura, cierre o fecha. Si está cerrado, isOpen es false y activeSlot es null.

```json
{
  "revisionId": "a149090c-7978-4ec5-bae2-b8abd7111007",
  "sequence": 23,
  "asOf": "2026-12-15T16:29:55Z",
  "service": {
    "timeZone": "America/Bogota",
    "localDate": "2026-12-15",
    "isOpen": true,
    "activeSlot": "morning",
    "nextChangeAt": "2026-12-15T16:30:00Z",
    "today": { "isExceptional": false, "opens": "08:00", "closes": "19:00", "middayStarts": "11:30", "afternoonStarts": "15:00" },
    "weeklyHours": [
      { "weekday": 0, "opens": "09:00", "closes": "18:00" },
      { "weekday": 1, "opens": null, "closes": null },
      { "weekday": 2, "opens": "08:00", "closes": "19:00" },
      { "weekday": 3, "opens": "08:00", "closes": "19:00" },
      { "weekday": 4, "opens": "08:00", "closes": "19:00" },
      { "weekday": 5, "opens": "08:00", "closes": "20:00" },
      { "weekday": 6, "opens": "08:00", "closes": "20:00" }
    ]
  },
  "categories": [{ "id": "drinks", "name": "Bebidas" }],
  "products": [{
    "id": "a149090c-7978-4ec5-bae2-b8abd7111001",
    "name": "Ficha de prueba",
    "category": "drinks",
    "description": "Ejemplo técnico",
    "priceCop": 1,
    "slots": ["morning", "midday"],
    "availability": "soldOut",
    "photo": null
  }]
}
```

Usar JSON camelCase, fechas comerciales YYYY-MM-DD, horas HH:mm y sellos UTC. weekday sigue el índice de [weeklyHours](../Frontend/src/data/business-hours.ts), domingo 0 y lunes 1. Un día cerrado se representa con horas nulas. Una foto contiene id, alt, thumbnailUrl y fullUrl. No exponer rutas internas, autores ni estados editoriales. Ingredientes, alérgenos y opciones dietéticas se omiten si se desconocen. Una foto de galería añade category, featured y opcionalmente title y description. Un hito incluye id, year, title, text y photo opcional.

## Sesión privada y permisos

T07-D1 configura la infraestructura y T07-D2 implementa las cuatro rutas de sesión. Para una ruta privada registrada bajo `/api/auth` o `/api/admin`, comprobar primero la disponibilidad criptográfica. Si el estado es Unknown, Unavailable o Blocked, devolver 503 `authentication_unavailable` antes de leer la cookie o validar CSRF. El mismo código aplica si la duración configurada es inválida o falla la protección criptográfica durante la operación. Con el servicio disponible, rechazar HTTP sin TLS con 400 `invalid_request`. Mantener `Cache-Control: no-store` en respuestas privadas de éxito y error. Los errores llevan ProblemDetails, sin redirecciones ni cabecera Location. Las sondas públicas mantienen su contrato.

La cookie de sesión `__Host-BWL.Auth` y la cookie antifalsificación `__Host-BWL.Antiforgery` usan HttpOnly, Secure, SameSite=Strict, Path=/ y omiten Domain. El ticket vence a las ocho horas por defecto, sin renovación por actividad. El servidor omite Expires y Max-Age al emitir las cookies. Exigir una única cabecera `X-CSRF-TOKEN` válida junto a la cookie antifalsificación en cada escritura, incluidas las de acceso anónimo. Rechazar el token ausente, duplicado, alterado o incompatible con la identidad con 400 `invalid_csrf`. Un campo de formulario no sustituye la cabecera.

El navegador accederá al panel y la API bajo el mismo origen HTTPS. No guardar credenciales ni tokens de sesión en localStorage. La sesión administrativa es independiente de las preferencias opcionales del visitante. Actualizar el inventario de privacidad antes de activar el editor.

| Método y ruta | Resultado previsto |
|---|---|
| GET /api/auth/antiforgery | Obtener el token para X-CSRF-TOKEN. El token autenticado se vincula a la sesión actual, incluso entre sesiones de la misma cuenta. |
| POST /api/auth/login | Validar userName y password con Identity. Confirmar una sesión independiente antes de emitir la cookie. Devolver 200 con userId y permissions o 401 genérico ante credenciales rechazadas. Sin registro público. Aplicar los límites de F2 antes de autenticar. |
| GET /api/auth/session | Identidad y capacidades verificadas contra SQLite. Sesión inválida o desactualizada devuelve 401. Si falla la consulta, devolver 503 y conservar la cookie. |
| POST /api/auth/logout | Con identidad y CSRF válidos, confirmar la revocación de esa sesión, eliminar ambas cookies y responder 204. Las copias del ticket pierden acceso. Las demás sesiones permanecen válidas. |

Solo POST /api/auth/login admite diez solicitudes por IP en cada ventana fija de 60 segundos. El control se ejecuta después de disponibilidad criptográfica y HTTPS, antes de cookies, CSRF, SQLite y credenciales. Consume cuota incluso una solicitud con token inválido o rechazada por concurrencia. Si se agota la cuota o la capacidad, responder 429 rate_limited, sin Set-Cookie, con no-store y Retry-After en segundos. No contabilizar ese rechazo como contraseña incorrecta. No se encolan solicitudes. Las demás rutas conservan sus contratos.

Para credenciales completas, una cuenta inexistente, inactiva, bloqueada o una contraseña incorrecta reciben el mismo 401 unauthenticated sin indicar intentos restantes, vencimiento del bloqueo ni Retry-After. La entrada malformada o con campos obligatorios vacíos conserva 400 invalid_request. Si falla la lectura o la persistencia, devolver 503 authentication_unavailable sin emitir una sesión. El bloqueo impide iniciar sesión y conserva las sesiones ya válidas.

Después de login y logout, descartar el token anterior y solicitar otro mediante GET /api/auth/antiforgery. El cliente debe esperar a que el navegador procese los cambios de cookies. Un token de otra sesión devuelve 400 invalid_csrf. Un ticket anterior sin identificador de sesión o ya revocado devuelve 401 unauthenticated.

Si falla la persistencia, devolver 503 authentication_unavailable sin emitir ni eliminar cookies. Ante una respuesta perdida o un fallo posterior al commit, comprobar GET /api/auth/session al recuperarse el servicio antes de asumir el resultado. Solo un cierre confirmado devuelve 204.

Validar antifalsificación en operaciones de escritura, incluido inicio y cierre de sesión. Comprobar en el servidor permisos de edición, publicación y disponibilidad. Inicialmente solo Daniel los tiene. Aprovisionar la cuenta fuera del repositorio. Respuestas privadas y vista previa con Cache-Control: no-store. Referencias de [Identity](https://learn.microsoft.com/en-us/aspnet/core/security/authentication/identity?view=aspnetcore-10.0) y [protección antifalsificación](https://learn.microsoft.com/en-us/aspnet/core/security/anti-request-forgery?view=aspnetcore-10.0).

## ARQ-02 · Revocación de sesiones y permisos

El logout de AUT-06 revoca únicamente la sesión actual, incluidas sus copias. La recuperación por consola de ARQ-05 revoca todas las sesiones del titular y exige un login ordinario. No hay ruta HTTP de alta, recuperación ni cierre global explícito. La comprobación de vida pública y la disponibilidad de almacenamiento son independientes del estado criptográfico privado.

**Implementación en S7, comprobaciones de escritura en S8 y gestión de sesión en React en S9.** Al cambiar el estado de cuenta, conceder o retirar permisos o cambiar la contraseña, actualizar el sello de seguridad de Identity en la misma transacción. Validar cuenta habilitada, sello y permisos vigentes en cada petición privada con ticket, sin renovar su vencimiento. Una sesión obsoleta devuelve 401 unauthenticated y se elimina la cookie de autenticación. Una sesión vigente sin el permiso requerido devuelve 403 forbidden. Si SQLite impide comprobar la sesión, denegar con 503 authentication_unavailable sin eliminar la cookie. Verificar de nuevo la autorización dentro de la transacción de escritura antes de confirmar cambios.

**Aceptación.** Abrir sesiones en teléfono y computador. Tras desactivar la cuenta, ambas reciben 401 en la siguiente petición privada. Tras retirar el permiso de publicar, las sesiones antiguas dejan de ser válidas y una sesión nueva sin ese permiso recibe 403 al publicar. Probar una escritura concurrente con la revocación. Ningún cambio puede confirmarse con permisos revocados previamente. La carta pública sigue accesible.

Referencia de [validación de identidad en cookies de ASP.NET Core](https://learn.microsoft.com/en-us/aspnet/core/security/authentication/cookie?view=aspnetcore-10.0).

## Operaciones privadas

Rutas relativas a **/api/admin**. En S8 el cliente genera un UUID no vacío como operationId por intención. El servidor asigna los identificadores de los recursos nuevos. Las mutaciones de negocio incluyen operationId único en el cuerpo o en un campo multipart. Comprobar operación y autor antes de reintentar. El mismo id con contenido equivalente normalizado devuelve el resultado previo y reutilizarlo para otro contenido devuelve 409 operation_conflict con los permisos correspondientes. Registrar el éxito en la misma transacción que el cambio. Aplicar la ventana de siete días de [ARQ-06](MODELO-DATOS.md#arq-06--retención-y-eliminación). Conservar la clave por autor tras vencer. El intento de reutilizarla devuelve 409 operation_conflict aunque ya se haya retirado el cuerpo. El GET de una clave vencida o ajena devuelve 404. Exigir sesión vigente y permiso original para divulgar un resultado. Si se desconoce el resultado y ya no hay registro, nunca inferir que la operación falló. Si se corta la conexión, consultar la operación y reconciliar la versión antes de repetir.

| Método y ruta | Intención y condiciones |
|---|---|
| GET /draft | 200 con borrador activo, baseRevisionId, draftVersion, productos y horario en una instantánea de solo lectura. Sin borrador, 404 not_found. |
| POST /draft | 201 con draftId, draftVersion y baseRevisionId. T02 parte de la publicación vigente. Sin publicación, carta vacía, versión 0 y BusinessSchedule.Regular(). Crear sin fuente exige edit. Restaurar con sourceRevisionId exige edit y publish, también al revalidar, repetir y recuperar. Ambas modalidades exigen sesión y antiforgery. Se resuelve la clave autorizada antes de evaluar una intención nueva. Cambiar de modalidad o fuente con la misma clave devuelve 409 operation_conflict. Fuente inexistente o no publicada, 404 not_found. Fuente vigente, 409 revision_conflict. Fuente inconsistente, 503 publication_unavailable. Si ya existe un borrador, 409 draft_conflict para una intención nueva. |
| POST /draft/discard | 204 sin cuerpo. Comprobar draftId y draftVersion bajo reserva. Un borrador inexistente, distinto u obsoleto devuelve 409 draft_conflict. Mantener intacta la publicación. |
| POST /draft/products | Alta con draftVersion, ficha e initialAvailability explícita según ARQ-01. 201 con draftId, productId y nueva draftVersion. |
| PUT /draft/products/{id} | Reemplazar datos editoriales y franjas, con initialAvailability solo para altas nunca publicadas. 200 con draftId y draftVersion. 404 not_found si el id no pertenece al borrador. |
| PATCH /draft/products/{id}/visibility | T04-A. Requiere edit y antiforgery. Cambia la ficha del borrador a included o retired. Devuelve 200 con draftId y draftVersion incrementada. Con versión vigente, 404 not_found si la ficha no pertenece al borrador y 422 invalid_product si una intención nueva solicita su visibilidad actual. Una repetición equivalente conserva el éxito original. El catálogo cambia solo tras publicar. |
| PUT /draft/schedule | Reemplazar semana, cortes y lista de excepciones. 200 con draftId y draftVersion. Las inconsistencias comerciales devuelven 422 invalid_schedule con errores por ruta. |
| PUT /draft/gallery | S10. Guardar orden, títulos, descripciones, destacados y referencias a fotos validadas. |
| PUT /draft/site | S10. Guardar historia, visión y canales visibles u ocultos. Sujeto a estimación editorial. |
| POST /photos | S10. Recibir multipart, validar y devolver referencia privada a la foto preparada. |
| GET /photos/{id}/{size} | S10. Servir para revisión una foto autorizada del borrador sin habilitar su ruta pública. |
| GET /draft/preview | Requiere edit. 200 con el borrador, su identidad, versión, base y diferencias. Las altas retiradas sin publicar permanecen en products y se excluyen de changes. Los cambios de visibilidad en fichas ya publicadas se comparan con la base. Admite cartas vacías, borradores sin cambios y fichas con precio pendiente. Sin borrador activo, 404 not_found. |
| POST /publications | T03-C. Exige publish y antiforgery. Publica el borrador identificado por draftId, draftVersion y baseRevisionId sin exigir comprobante de vista previa. La persona que confirma queda como autora. 201 con revisionId igual a draftId y sequence. 409 draft_conflict por identidad o versión y revision_conflict por base. 422 invalid_product por ficha incompleta o invalid_publication por carta vacía o sin diferencias editoriales. |
| GET /publications | T07-A. Exige sesión vigente y publish. Devuelve 200 con items de publicaciones históricas. Excluye la vigente y toda revisión sin publicar. Orden por fecha de publicación descendente e identificador ascendente en empates. Sin historial devuelve items vacío. Solo lectura y sin caché. |
| GET /availability | T05-A. Exige sesión vigente y availability. Devuelve 200 con revisionId, sequence e items de la publicación activa, incluidos los agotados. Sin publicación válida o con datos operativos incompletos devuelve 503 publication_unavailable. |
| POST /availability/batches | T05-B. Exige sesión vigente, availability y antiforgery. Aplica un cambio individual o masivo sobre la publicación vigente y devuelve 201 con el lote confirmado. Un lote vacío, duplicado o con algún estado redundante se rechaza íntegramente con 422 invalid_batch. |
| POST /availability/batches/{id}/undo | T05-C. Sesión, availability y antiforgery. Solo el autor del lote ordinario puede deshacerlo. Devuelve 201 con un nuevo lote compensatorio. Un lote inexistente o ajeno devuelve 404 not_found. Una intención nueva sobre un lote ya revertido, un compensatorio o un historial con inconsistencias detectables devuelve 422 invalid_batch. Ver [precondiciones y reintentos](API-DTO.md#L85). |
| GET /operations/{id} | T02-D. Recuperar el resultado confirmado del autor con sesión y permiso original vigentes. 200 con el recibo, 404 si falta, es ajeno o venció. Consultar no renueva la vigencia. |

Cada escritura sobre un borrador existente requiere su id y versión actual. Al editar, devolver la versión nueva. Descartar y publicar consumen el borrador. Antes de publicar, validar de nuevo la revisión base y todos los datos. Nombre, categoría, descripción, precio final en COP y al menos una franja son obligatorios para una ficha incluida. Nunca enviar el borrador completo para cambiar existencias.

### ARQ-08 · Fotografías y metadatos

**Implementación en S10, dimensionamiento en S7 y prueba de recursos en S11.** Límites iniciales propuestos por archivo para el MVP. Ajustar con muestras reales y memoria del servidor antes de habilitar cargas. Un archivo por petición, hasta 10 MiB de contenido, 16 millones de píxeles y 6000 px por lado. Aceptar JPEG, PNG o WebP estáticos. Aplicar límites de transporte con margen para multipart y verificar el tamaño real durante la lectura. Comprobar firma, formato decodificado y dimensiones antes de reservar el mapa de píxeles completo. Rechazar animaciones y archivos dañados.

Procesar una imagen a la vez por instancia, con presupuesto inicial de 15 segundos y 256 MiB para el trabajo. Rechazar o cancelar cuando se excedan límites. Aplicar orientación y convertir a sRGB antes de recodificar los derivados. Eliminar EXIF, GPS, IPTC, XMP, comentarios y miniaturas incrustadas. Nunca servir el archivo original. Conservar solo la copia saneada y los derivados necesarios. Limpiar temporales ante éxito, interrupción o error.

**Aceptación.** Probar el límite exacto y un byte adicional (413), exceso de píxeles, falsa extensión, archivo truncado y animación (422). Verificar con un lector de metadatos que la orientación visible se conserva y que el archivo procesado y sus derivados carecen de ubicación, autor y dispositivo. Simular tiempo agotado y dos cargas simultáneas. La anterior sigue publicada si falla la sustitución y no quedan temporales expuestos.

Referencia de [OWASP para carga de archivos](https://cheatsheetseries.owasp.org/cheatsheets/File_Upload_Cheat_Sheet.html).

### Ejemplo de lote desde el teléfono

Tras mostrar nombres y cantidad, Daniel confirma una vez. Estos identificadores son de prueba.

```json
{
  "operationId": "d32c020d-397d-43cb-b8c5-0463c950bfd2",
  "revisionId": "a149090c-7978-4ec5-bae2-b8abd7111007",
  "availability": "soldOut",
  "items": [
    { "productId": "a149090c-7978-4ec5-bae2-b8abd7111003", "stockVersion": 4 },
    { "productId": "a149090c-7978-4ec5-bae2-b8abd7111002", "stockVersion": 9 }
  ]
}
```

### Errores

Usar ProblemDetails con código estable. 400 para formato inválido o antifalsificación fallida, 401 sin sesión, 403 sin permiso, 404 recurso ausente o no público, 409 conflicto de versiones, 413 archivo demasiado grande, 422 reglas comerciales incumplidas y 503 cuando no se pueda obtener una publicación válida o completar una operación privada por indisponibilidad temporal de la infraestructura necesaria. `503 authentication_unavailable` puede producirse incluso tras validar correctamente la sesión. Por sí solo no indica que la sesión sea inválida y no debe provocar su cierre automático en el panel administrativo. Un filtro válido sin resultados no constituye un fallo de disponibilidad. No devolver excepciones internas ni secretos. El ejemplo muestra los campos relevantes. Interpretar `code` junto con `status` y evitar depender del texto de `title`. Ver [causas y recuperación](API-DTO.md#errores-comprobables).

```json
{
  "status": 409,
  "title": "Conflict",
  "code": "stock_conflict",
  "conflictingProductIds": ["a149090c-7978-4ec5-bae2-b8abd7111002"]
}
```

En este ejemplo tampoco cambia el primer producto. Actualizar la lista, presentar diferencias y pedir una nueva confirmación. Para fechas duplicadas, devolver 422 e identificar las posiciones de la lista afectadas antes de construir el calendario.

### Contingencia

La copia estática de la última carta pública se servirá independientemente de la API en S11. Incluir sequence y asOf. Si la API falla, indicar que la copia puede estar desactualizada y permitir consulta manual de toda la carta sin mostrar una franja antigua como actual. Sin copia válida, mostrar indisponibilidad y reintento. Nunca recurrir a las fichas de demostración en producción.
