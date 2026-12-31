# Arranque local en Windows

Entorno comprobado con Node 26.13.1, npm 11.20.0 y SDK .NET 10.0.404. Abrir dos terminales PowerShell en la raíz de Delivery.

## Terminal 1 · API

```powershell
dotnet run --project .\Backend --no-launch-profile --urls http://127.0.0.1:5080
```

## Terminal 2 · React

```powershell
Set-Location .\Frontend
npm.cmd ci
npm.cmd run dev
```

Abrir [Inicio](http://127.0.0.1:5173/). Comparar [salud directa](http://127.0.0.1:5080/api/health) y [salud por Vite](http://127.0.0.1:5173/api/health). Ambas deben devolver HTTP 200 y `{"status":"ok"}`. Detener cada proceso con Ctrl+C. Repetir npm ci en una instalación nueva o si cambia el lockfile.

## Flujo y límites

- Vite sirve index.html. main.tsx monta la aplicación en modo estricto. Inicio funciona sin API. El navegador solo solicita recursos locales.
- App compone SiteHeader, main con Introduction y SiteFooter. Los tres componentes viven en Frontend/src/components. La navegación usa anclas HTML y destinos con tabIndex negativo para aceptar el foco sin agregar paradas a Tab. La marca apunta a #inicio, el salto a #contenido y el retorno a #cabecera.
- Vite reenvía /api a Kestrel en desarrollo. Esto permite probar el contrato desde el mismo origen sin abrir CORS. Reservar 5173 y 5080 en la máquina. El proxy de producción queda pendiente.
- Program.cs expone una comprobación del proceso con Minimal API. El SDK Web incluye ASP.NET Core. Aún no hay persistencia ni datos comerciales.
- React y React DOM renderizan TSX. El plugin de React integra la recarga en desarrollo. TypeScript y los tipos de React verifican el código. ESLint, @eslint/js y typescript-eslint aplican reglas recomendadas. Fontsource sirve Nunito latina sin contactar a Google. El lockfile fija el árbol instalado.
- tokens.css concentra los valores de [diseño](DESIGN.md). base.css aplica composición, foco y movimiento. El [consentimiento](PRIVACIDAD-TECNICA.md) solo usa localStorage cuando hay servicios opcionales configurados. La lista está vacía.
- main.tsx selecciona LegalPage para los tres valores conocidos del parámetro documento. Estas páginas no montan la carta ni activan servicios. Las demás URL muestran App con sus cinco destinos. El retorno a #pie se resuelve tras montar React.

## Transición aprobada a la API comercial · S6 T6

La revisión técnica aprobó el monolito modular en .NET 10 Minimal API, REST/JSON, EF Core 10, SQLite, ASP.NET Core Identity, xUnit y WebApplicationFactory. La demo continúa con datos locales. Ver [modelo de datos](MODELO-DATOS.md), [contratos HTTP](API-CONTRACTS.md) y [requisitos de Daniel](GESTION-CARTA.md). No se ha elegido alojamiento.

En S7 T03–T05, [Features](../Backend/Features/) contiene el dominio en memoria. Catalog conserva la identidad comercial mediante ProductId. Publishing prepara revisiones sin aplicar escrituras. Availability controla el estado operativo por producto. Scheduling resuelve la hora de Bogotá con TimeProvider. [Backend.Tests](../Backend.Tests/) cubre dominio y persistencia. T06-E verifica vida y disponibilidad con Kestrel local. T07-A incorpora el modelo de Identity. WebApplicationFactory queda para T08.

[EditorialIdentity](../Backend/Features/Authentication/EditorialIdentity.cs) registra AddIdentityCore y el almacén EF en el contexto existente. El único paquete directo nuevo es Microsoft.AspNetCore.Identity.EntityFrameworkCore 10.0.16, de la misma versión que el proveedor. Se adoptó el [modelo de usuarios sin roles](https://learn.microsoft.com/en-us/aspnet/core/security/authentication/customize-identity-model?view=aspnetcore-10.0) porque el MVP asigna tres permisos individuales. Cada [política](https://learn.microsoft.com/en-us/aspnet/core/security/authorization/claims?view=aspnetcore-10.0) exige autenticación y un claim bwl:permission con el valor exacto edit, publish o availability. Ninguno implica los demás.

Las políticas evalúan una identidad ya autenticada. T07-D1 registra SignInManager y el esquema Identity.Application. D2 comprueba IsActive al iniciar sesión. En T07-E1, [EditorialSessionValidator](../Backend/Features/Authentication/EditorialSessionValidator.cs) contrasta la cuenta activa, SecurityStamp y el conjunto de permisos en una consulta sin seguimiento al emitir el ticket y al validarlo en cada petición privada. El ticket conserva su vencimiento original. El registro de servicios no aprovisiona usuarios.

ARQ-02 exige canalizar los cambios de estado, contraseña y permisos por [EditorialSecurityChanges](../Backend/Features/Authentication/EditorialSecurityChanges.cs). Cada operación usa su propio contexto y transacción SQLite para guardar el cambio junto al nuevo sello de Identity. Modificar directamente las tablas o los claims puede eludir la rotación. En S8-T06-C [OperationJournal](../Backend/Features/Operations/OperationJournal.cs) asume esa comprobación dentro de la transacción inmediata usando el mismo contexto EF privado que EditorialSessionValidator. OperationJournal los resuelve en un ámbito propio, separado del ámbito HTTP. La política de la ruta y la validación antiforgery de S7 siguen siendo necesarias. El servicio obtiene autor y vencimiento del ticket autenticado y determina el permiso por el tipo elegido en servidor. La recuperación debe autorizar antes de leer la clave y exigir el permiso original antes de entregar un resultado. Ver las [limitaciones de la revisión D](SPRINT-08.md#hallazgos-de-la-revisión-transversal). El delegado sintético de T06-D recibe secuencia y cancelación. Los borradores usan la sobrecarga restringida de T02-A descrita a continuación. La [validación sintética](SPRINT-08.md#s8-t06-c--autorización-transaccional-y-versiones) debe repetirse por escritor real.

### Integración obligatoria de escritores comerciales de S8

1. Aplicar la política específica de S7 y antiforgery en la ruta privada. Construir OperationRequest a partir del DTO validado. El servidor fija tipo y recurso canónico. Incluir todas las precondiciones en el contenido usado para la huella y usar esos mismos valores al ejecutar.
2. Entrar por OperationJournal.ExecuteAsync sin consultar previamente el estado comercial. Evitar lecturas comerciales previas. El servicio reserva la escritura, revalida sesión y permiso, resuelve la clave y solo entonces compara versiones para una intención nueva.
3. Para T02 usar [DraftChange](../Backend/Features/Operations/OperationJournal.Drafts.cs). Recibe una instantánea sin entidades rastreadas de la publicación al crear (null sin publicación) o del borrador activo al editar. Devuelve una decisión compatible con el comando o un rechazo tipado. En product.replace el recurso canónico es el GUID de producto en formato D. Solo el journal conoce el contexto, conexión y transacción, aplica diferencias, construye el resultado y guarda el recibo antes de confirmar. Un rechazo termina sin guardar. Las ediciones privadas no avanzan Sequence.
4. Recuperar únicamente por RecoverAsync con autor derivado del ticket y permiso de la operación original. Desde S8-T02-D [GET de operaciones](../Backend/Features/Operations/OperationEndpoints.cs) exige autenticación. El journal revalida la sesión dentro de la transacción inmediata y limita la búsqueda al autor. La reserva serializa la lectura frente a revocaciones. La rama de consulta termina antes de comparar versiones o ejecutar un delegado. No guarda cambios, no renueva la retención y no requiere que siga existiendo el borrador.
5. Antes de aprobar cada escritor, revisar la ruta completa hasta la persistencia y probar ambos órdenes de revocación, permisos, conflictos, repetición, respuesta perdida y rollback de datos, versiones, secuencia y registro. La inyección de dependencias permite acceder directamente al contexto. Esta regla de integración requiere verificación explícita por escritor.

**S8-T02-B.** [Las tres rutas](../Backend/Features/Publishing/DraftEndpoints.cs) aplican edit. Crear sin fuente y descartar emplean el recurso canónico draft, con contenido vacío para crear y draftId y draftVersion para descartar. [ReadDraftAsync](../Backend/Features/Operations/OperationJournal.ReadDraft.cs) abre una conexión SQLite de solo lectura en el ámbito privado del journal. La transacción diferida fija la instantánea al revalidar la sesión. El puntero, la revisión, las fichas y el horario proceden de esa misma vista. La consulta comprueba de nuevo el vencimiento antes de devolver el DTO. No escribe recibos ni reserva un turno de escritura. En T07-B el mismo recurso distingue draft.restore con sourceRevisionId en la huella. El tipo persistido exige edit y publish para repetir y recuperar el resultado. Ver [restauración editorial](SPRINT-08.md#L730).

**S8-T03-A.** GET /api/admin/draft/preview reutiliza el grupo edit y ReadDraftAsync. Dentro de la misma transacción de solo lectura reconstruye la revisión publicada que identifica BaseRevisionId. Si la referencia no existe o apunta a una revisión sin publicar, no entrega una comparación parcial. [La comparación](../Backend/Features/Publishing/DraftDto.Preview.cs) usa los valores del DTO editorial y excluye los metadatos de revisión. Las comprobaciones exclusivas de publicación solo se aplican al reconstruir la base publicada. El borrador admite contenido pendiente de completar. La vista previa no crea revisiones, registros de operaciones ni marcas de lectura.

**S8-T03-D.** La primera consulta de [revalidación de la sesión](../Backend/Features/Authentication/EditorialSessionValidator.cs) dentro de la transacción diferida de ReadDraftAsync fija la instantánea WAL. El permiso edit se comprueba con los permisos revalidados en esa vista. Si la revocación ya se confirmó al fijarla, la petición recibe 401 aunque el middleware hubiera admitido la sesión. Una lectura ya autorizada puede terminar con su instantánea completa mientras se confirma una revocación. Se vuelve a verificar el vencimiento antes de devolver el resultado. La siguiente consulta con la sesión revocada recibe 401. [Evidencia de ambos órdenes](SPRINT-08.md#L531).

**S8-T03-B.** [PublishAsync](../Backend/Features/Operations/OperationJournal.Publication.cs) es una capacidad interna del journal. El llamador aporta el contexto de autenticación y los identificadores y versión revisados. El servicio fija publication.create, el recurso publications y las precondiciones de la huella. Ningún delegado de altas o edición puede usar ese tipo. La misma transacción inmediata de RunAsync comprueba sesión y publish, resuelve reintentos y luego verifica identidad, DraftVersion y base frente al borrador activo y la publicación vigente.

La comparación usa el contenido que prepara MenuRevision.Prepare y la proyección de vista previa. Solo se admite una carta con fichas incluidas y cambios editoriales. La fecha UTC y el autor del ticket se fijan al sellar. El [orden de guardado](MODELO-DATOS.md#L183) mantiene la confirmación bajo control exclusivo del journal.

**S8-T03-C.** [POST /api/admin/publications](../Backend/Features/Publishing/DraftEndpoints.cs) se registra fuera del grupo edit y exige publish. El middleware privado valida antiforgery. La ruta comprueba el formato JSON y entrega los cuatro valores a PublishAsync. La sesión se revalida bajo la reserva de escritura y su vencimiento se comprueba antes de confirmar o devolver un resultado. El journal compara la huella antes de consultar el borrador. La repetición devuelve el 201 almacenado y GET /api/admin/operations/{id} lo envuelve en 200 tras verificar autor y permiso original. Ninguna de esas lecturas reconstruye el recibo desde la publicación vigente.

**S8-T02-C.** [Edición privada](../Backend/Features/Publishing/DraftEndpoints.Edit.cs) usa la misma política de grupo. Se separa operationId y se conserva el contenido JSON restante para la huella V1 y la interpretación del comando. El recurso es draft/products para el alta, el GUID canónico de ruta para el reemplazo y draft/schedule para el horario. El identificador nuevo lo genera el servidor y se devuelve en el recibo. Solo una intención nueva con versión vigente llega al delegado. La visibilidad se toma de la instantánea. El journal comprueba disponibilidad inicial y referencias, aplica las diferencias e incrementa DraftVersion una sola vez para los tres tipos de edición. La repetición se resuelve antes de comparar versiones.

**S8-T04-A.** La [ruta de visibilidad](../Backend/Features/Publishing/DraftEndpoints.Edit.cs) exige edit y usa product.visibility. La huella V1 incluye el recurso de ruta y el borrador con GUID canónicos, la versión esperada y el literal de visibilidad. Los demás tipos mantienen sus huellas. [StageDraftAsync](../Backend/Features/Operations/OperationJournal.Drafts.cs) resuelve la fila rastreada por revisión y producto, rechaza la redundancia y modifica solo Visibility. El contador común incrementa DraftVersion y el journal confirma la operación sin avanzar Sequence. El reemplazo de ficha conserva su protección frente a cambios indirectos.

[MenuRevision.RetainsEntry](../Backend/Features/Publishing/MenuRevision.cs) conserva las fichas incluidas y las que tienen existencias, incluso retiradas. La [comparación](../Backend/Features/Publishing/DraftDto.Preview.cs) aplica la misma regla antes de comparar contenido y orden. La instantánea ya validó que solo las fichas sin existencias tienen initialAvailability. Así, la vista previa reconoce las altas retiradas sin consultar el estado operativo ni exigir que las fichas estén completas. El listado privado conserva todas las fichas.

**S8-T05-A.** GET /api/admin/availability comparte con borrador y vista previa la [lectura privada](../Backend/Features/Operations/OperationJournal.ReadDraft.cs). La validación de sesión fija la instantánea WAL en una conexión de solo lectura. El journal exige availability y vuelve a comprobar el vencimiento tras materializar la respuesta. Una vez autorizado, lee SiteState y emplea el [lector de la revisión publicada](../Backend/Data/PublicMenuReader.cs) dentro de esa misma transacción. El catálogo público sigue abriendo su propia instantánea sin consultar Identity y conserva su DTO.

La selección procede de VisibleProducts sin filtro de franja. El estado y la versión de cada producto provienen de la misma fila de Availability. El GET descarta la respuesta completa si la publicación es inválida o falta una disponibilidad. Se distingue el fallo de autenticación privada de la falta de publicación válida según [los errores del contrato](API-DTO.md#L97). No se incorporaron capacidades de escritura.

**S8-T05-B.** El [escritor de lotes](../Backend/Features/Operations/OperationJournal.Availability.cs) recibe el contexto HTTP y el DTO. OperationJournal reserva la escritura, revalida la sesión y availability, y resuelve la clave antes de comprobar las precondiciones en OperationVersions. Para availability.batch sobre availability/batches el propio journal ejecuta la operación sin delegado externo. Reutiliza la instantánea publicada de T05-A bajo la reserva y prepara todos los StockChange antes de aplicar Availability.Change a las filas seleccionadas.

StockBatch vincula autor, operación, publicación y secuencia resultante. Cada StockChange conserva estado anterior, destino y versión resultante. OperationSuccess.Batch recoge los valores aplicados. El journal guarda cambios, lote y recibo, incrementa la secuencia una vez y comprueba el vencimiento antes del único commit. El borrador queda intacto.

**S8-T05-C.** La [reversión](../Backend/Features/Operations/OperationJournal.Undo.cs) identifica el recurso mediante el lote de la ruta. El journal resuelve el reintento autorizado antes de leer el original bajo la reserva de escritura. Comprueba autor, carácter ordinario, ausencia de compensación directa, revisión, secuencia e historial. Si conserva el recibo, coteja metadatos, huella de la intención original y resultado por producto. Para una marca limpia comprueba la clave compuesta y la correspondencia temporal con el lote. Véase el [límite de evidencia histórica](MODELO-DATOS.md#L232).

OperationVersions compara elegibilidad y versiones resultantes. El escritor de T05-B contrasta el estado vigente con el registrado y prepara la compensación con ReversesBatchId. El destino anterior es común porque el lote original impone un destino único, dos estados posibles y ningún cambio redundante. Se usa la misma transacción hasta la comprobación de vencimiento y el commit.

### T07-D1 · Cookies y antifalsificación

[EditorialAuthentication](../Backend/Features/Authentication/EditorialAuthentication.cs) usa el proveedor de T07-C para ambas cookies. La variable opcional `Authentication__LifetimeHours` admite horas enteras positivas dentro del intervalo representable. Al omitirla se aplican ocho horas. La emisión fija el vencimiento absoluto, desactiva persistencia y renovación incluso si el llamador solicita otra duración. La configuración inválida mantiene cerrado el acceso privado.

[EditorialAccess](../Backend/Features/Authentication/EditorialAccess.cs) ordena explícitamente el enrutamiento, la comprobación de disponibilidad y HTTPS, la autenticación, la validación de IAntiforgery y la autorización. Este orden evita que Minimal API inserte automáticamente la autenticación antes de la comprobación. Las rutas privadas se agrupan bajo `/api/auth` y `/api/admin`. GET, HEAD y OPTIONS deben permanecer sin efectos de escritura. Las demás solicitudes requieren la cabecera y la cookie incluso si se permite acceso anónimo. Las rutas públicas ignoran la cookie administrativa. Ver el [contrato HTTP](API-CONTRACTS.md#sesión-privada-y-permisos).

#### T07-D2 · HTTPS local y flujo de autenticación

El arranque sin parámetros conserva Vite en 127.0.0.1:5173 y la API HTTP en 127.0.0.1:5080 para la demo pública. El modo [dev.ps1 -TlsDirectory](../dev.ps1) usa exclusivamente HTTPS en 5443 y 5444. [Vite](../Frontend/vite.config.ts) hace de proxy local. Así se evita instalar un segundo proxy y se conserva un único origen del navegador.

1. Preparar un perfil de navegador aislado y material TLS temporal autorizado, separado de los protectores de Data Protection. El certificado debe incluir 127.0.0.1 como IP en el SAN. Restringir la lectura de la clave privada a la cuenta de desarrollo. Para generar certificados persistentes o cambiar la confianza de Windows se necesita autorización específica.
2. Seleccionar Development o Testing y configurar Storage__DatabasePath, DataProtection__KeysPath y DataProtection__TrustPath para ese entorno. En modo TLS, si no se ha indicado entorno, el script selecciona Development. Solo el proceso de Vite recibe NODE_EXTRA_CA_CERTS para validar el servidor local. El navegador abre https://127.0.0.1:5443/ y usa rutas relativas. El proxy HTTPS admite las cuatro rutas de autenticación y /api/health. Excluye /api/ready y retira las cookies de las solicitudes de recursos que no son de la API.
3. Solicitar el token anónimo y enviar su valor en X-CSRF-TOKEN al iniciar sesión. El [backend](../Backend/Features/Authentication/AuthenticationEndpoints.cs) comprueba las credenciales con Identity, emite la cookie de sesión y elimina la cookie antifalsificación anterior. Repetir GET antiforgery con la nueva identidad antes de escribir. Al cerrar sesión el servidor elimina ambas cookies. Solicitar otro token anónimo antes del siguiente acceso.
4. Comprobar que el navegador rechaza una autoridad desconocida sin omitir errores TLS. En el perfil autorizado verificar los atributos, el almacenamiento, el envío de cookies y el rechazo de tokens anteriores. No imprimir credenciales, cookies ni tokens. Las capacidades devueltas por session proceden del ticket validado.

### AUT-06 · Cierre individual aprobado

Cada inicio tiene su propia sesión. El cierre revoca únicamente esa sesión y sus copias, conservando las demás sesiones del titular y las de otras cuentas. Los cambios de seguridad mantienen la invalidación por SecurityStamp de E1. El cierre explícito de todas las sesiones queda fuera del MVP.

E2.1 aporta [almacenamiento y limpieza](MODELO-DATOS.md#sesiones-administrativas-t07-e21). En E2.2, [EditorialSessions](../Backend/Features/Authentication/EditorialSessions.cs) comprueba la cuenta dentro de la transacción de escritura y confirma el alta en OnSigningIn antes de adjuntar bwl:session al ticket. El vencimiento se calcula una vez en segundos UTC. El validador contrasta en la consulta de E1 el titular, la vigencia y la ausencia de revocación. Rechaza los tickets sin identificador único. [SessionAntiforgery](../Backend/Features/Authentication/SessionAntiforgery.cs) vincula el token autenticado al mismo identificador dentro de los datos protegidos. El identificador no se incluye en la respuesta JSON.

El cierre revalida dentro de la transacción, exige una única actualización condicional y confirma antes de eliminar cookies. SQLite y la entrega HTTP son operaciones separadas. Si falla la entrega tras confirmar el alta, la fila sin ticket entregado queda sujeta a vencimiento y limpieza. Si falla tras confirmar el cierre, el ticket queda revocado igualmente. En S8, revalidar también la sesión dentro de cada transacción de escritura comercial.

| Límite | Responsabilidad prevista |
|---|---|
| Program.cs | Configurar dependencias, manejo de errores, autenticación y grupos de rutas. Conservar /api/health sin cambios. |
| Endpoints | Separar lectura pública, sesión y editor. Traducir entradas HTTP a operaciones y devolver DTO o ProblemDetails. |
| Contracts | Solicitudes de escritura separadas de respuestas públicas y privadas. Evitar serializar directamente entidades de EF. |
| Services | Resolver horario con TimeProvider, validar publicaciones, cambiar existencias y coordinar transacciones. |
| Data | DbContext, configuración de claves, relaciones, índices y migraciones. Usar EF Core directamente mientras sea suficiente. |
| Almacenamiento | Preparar fotos antes de referenciarlas, separar vistas previas privadas y derivados públicos. |
| Backend.Tests | xUnit para reglas puras y WebApplicationFactory con SQLite temporal aislado para integración. |

Crear cada módulo cuando tenga su primer caso de uso. No hay necesidad identificada de microservicios, una segunda API, un repositorio por entidad ni un intermediario de comandos. Mantener el mismo origen para navegador y API facilita la sesión privada. La copia de contingencia debe poder servirse incluso si Kestrel deja de responder.

### ARQ-04 · Claves de ASP.NET Core Data Protection

**Implementación en S7 y ensayo de despliegue en S11.** Persistir el anillo de claves fuera del repositorio, la raíz pública y los directorios reemplazados al publicar. Un almacén por entorno y un nombre de aplicación estable dentro del mismo entorno. Restringir permisos a la identidad del servicio y al proceso autorizado de respaldo. Configurar explícitamente cifrado en reposo mediante certificado de despliegue o protector administrado por el alojamiento. Mantener el material de descifrado separado del anillo y de sus copias, bajo custodia de BakedWithLove.

Permitir rotación normal y conservar claves y protectores anteriores mientras deban descifrarse datos vigentes. No borrar claves como mecanismo habitual de cierre de sesión. Si se detecta compromiso, revocar las claves afectadas, renovar el material y forzar nueva autenticación. Si el almacén persistente no está disponible, bloquear el acceso privado y avisar al operador. No sustituirlo silenciosamente por claves efímeras.

**Aceptación.** Reiniciar y redesplegar con sesión válida. Debe seguir siendo legible si el usuario conserva permisos. Verificar aislamiento entre pruebas y producción, imposibilidad de leer el anillo sin el protector y recuperación desde copia cifrada en entorno aislado. Después de restaurar una base antigua, invalidar sesiones previas y revisar permisos antes de reabrir el editor para evitar recuperar accesos revocados.

Referencia de [configuración de Data Protection](https://learn.microsoft.com/en-us/aspnet/core/security/data-protection/configuration/overview?view=aspnetcore-10.0).

#### T07-C1 · Primera instalación y arranque

El operador prepara una raíz absoluta y privada en un volumen persistente, fuera del repositorio, la publicación y la raíz web. `DataProtection__KeysPath` indica esa raíz. Dentro prepara `<entorno>/Keys` vacío. El entorno admite Development, Testing, Staging o Production. [ProtectionStorage](../Backend/Features/Authentication/ProtectionStorage.cs) deriva el nombre `BakedWithLove.<entorno>` y rechaza rutas relativas, segmentos de ascenso y enlaces en la ruta. El operador debe impedir que otras identidades sustituyan los directorios o sus padres. Reservar escritura al servicio y lectura del anillo al respaldo autorizado.

Desde C3 también se requiere `DataProtection__TrustPath`. Preparar un directorio privado absoluto, externo al repositorio y al despliegue, sin solapamiento con la raíz de claves. En Linux usar 0700. Separar su custodia de la del anillo y de los certificados. Una configuración sin este directorio mantiene deshabilitada la protección privada. No hay adopción automática de anillos anteriores a C3.

- En Windows, ejecutar la instalación y el servicio con la misma cuenta y perfil. Usar permisos NTFS restringidos y dejar sin definir `DataProtection__CertificatePath`. DPAPI protege las claves para el usuario actual. Copiar el anillo por sí solo no permite trasladarlo a otra máquina.
- En Linux, preparar la raíz, el directorio del entorno y Keys con permisos 0700. `DataProtection__CertificatePath` apunta a un archivo PEM externo al almacén, con certificado RSA vigente de al menos 2048 bits y su clave privada, montado como secreto de solo lectura para el servicio (0400). Mantener el PEM separado de las copias. Comprobar propietario, ACL y permisos efectivos en el alojamiento. El proceso solo recibe rutas. Nunca incluir el contenido del PEM en configuración, argumentos, registros o instrucciones de soporte.

Solo para una primera instalación autorizada, el operador verifica la identidad del servicio, el entorno y el destino. Ejecuta la API con el único argumento `--provision-data-protection` en una consola interactiva y confirma el nombre exacto de la aplicación. El proceso termina sin servir HTTP. [EditorialDataProtection](../Backend/Features/Authentication/EditorialDataProtection.cs) reserva `<entorno>/initial-key` mediante creación exclusiva, genera una clave con el framework y comprueba su lectura antes de completar el registro con aplicación, identificador del protector e identificador de la primera clave. Un fallo puede dejar un registro incompleto. Conservar la evidencia y revisar la instalación antes de intervenir.

En el arranque habitual, [ProtectedKeyRepository](../Backend/Features/Authentication/ProtectedKeyRepository.cs) comprueba el registro y la clave inicial al acceder al repositorio XML nativo. Rechaza escrituras de claves sin la envoltura cifrada esperada. Ante pérdida del registro, del anillo o de ambos, recuperar el conjunto desde una copia verificada. No repetir el aprovisionamiento como procedimiento de recuperación. El registro no sustituye los permisos ni constituye una prueba de integridad frente a un atacante con escritura.

Conservar el registro junto al anillo para el ensayo de S11. C1 vincula el registro al SID de Windows o a la huella del certificado inicial. C3 permite reconocer este certificado entre los históricos.

#### T07-C2 · Disponibilidad criptográfica privada

[KeyRingAvailability](../Backend/Features/Authentication/KeyRingAvailability.cs) comprueba el almacén al iniciar el servicio y cada cinco segundos, incluso sin tráfico. [KeyRingInspection](../Backend/Features/Authentication/KeyRingInspection.cs) lee el registro y los XML, compara sus huellas SHA-256 con la última comprobación correcta y verifica las claves con un gestor nuevo sin generación automática. Si existe una ruta de certificado, vuelve a cargarlo. También escribe y lee un byte en un archivo exclusivo que se elimina al cerrar.

El intervalo concentra el coste de lectura y descifrado en una sola comprobación periódica por proceso. [El proveedor privado](../Backend/Features/Authentication/GuardedProtectionProvider.cs) consulta el estado en memoria antes y después de proteger o descifrar, también para propósitos anidados. Solo acepta Available. Las escrituras de claves pasan por una comprobación adicional antes y después de persistir. La integración HTTP privada sigue pendiente.

Un fallo puede pasar inadvertido hasta la siguiente inspección más su duración. Si la comprobación se retrasa o se atasca, el último resultado válido caduca a los diez segundos desde que empezó la inspección satisfactoria. La aplicación mide ese plazo con un reloj monotónico. Un cambio que se revierta entre dos lecturas puede pasar inadvertido. El plazo limita el uso del estado anterior, no garantiza una alerta en diez segundos.

| Estado | Comportamiento |
|---|---|
| Unknown | Denegar hasta completar la primera comprobación. |
| Available | Permitir mientras el resultado siga vigente. |
| Unavailable | Denegar ante errores de acceso o E/S transitorios. Reabrir solo tras comprobar el mismo conjunto íntegro y recuperar escritura. Si al arrancar no se pudo resolver la configuración, corregirla y reiniciar. |
| Blocked | Denegar ante pérdida, corrupción o cambio inesperado. La reaparición de los archivos no levanta el bloqueo. |

Cuando detecta una pérdida o sustitución, el monitor intenta crear `<aplicación>.blocked` en la raíz de confianza y `protection.blocked` junto a `initial-key`. Cualquiera de los dos impide utilizar o aprovisionar el anillo tras reiniciar. Si fallan ambas escrituras, el bloqueo queda en memoria y el monitor emite una alerta. Mantener el editor cerrado y evitar el reinicio automático hasta revisar el incidente. Los diagnósticos registran transiciones sin rutas, excepciones, identificadores de claves ni contenido de archivos.

#### T07-C3 · Rotación, revocación y recuperación

[RingInventory](../Backend/Features/Authentication/RingInventory.cs) guarda fuera del anillo las huellas SHA-256 del registro, las claves y las revocaciones. El aprovisionamiento crea el inventario una sola vez. Para agregar una clave o una revocación, el repositorio verifica primero el inventario vigente, contrasta el nuevo XML con el que pidió escribir el framework y sustituye el inventario mediante un archivo temporal. Se presupone un único escritor. La escritura del XML y la del inventario son dos operaciones separadas. Una interrupción entre ellas deja una discrepancia que exige revisión. El servicio nunca reconstruye la referencia al arrancar.

ASP.NET Core conserva la rotación automática predeterminada de 90 días. Al renovar el certificado RSA, configurar el nuevo en `DataProtection__CertificatePath` y los anteriores en `DataProtection__PreviousCertificatePaths__0`, `__1` y sucesivos. El certificado activo debe estar vigente. Un certificado histórico vencido puede seguir descifrando. Mantener los protectores necesarios para la clave inicial, claves anteriores y respaldos. Reiniciar con la configuración revisada y verificar datos anteriores y nuevos antes de habilitar el acceso. Renovar el certificado no vuelve a cifrar los XML anteriores. Ver la [configuración de certificados de ASP.NET Core](https://learn.microsoft.com/en-us/aspnet/core/security/data-protection/configuration/overview?view=aspnetcore-10.0).

La caché nativa puede seguir usando un anillo anterior durante su actualización. El proveedor contrasta el identificador del [formato documentado de Data Protection](https://learn.microsoft.com/en-us/aspnet/core/security/data-protection/implementation/authenticated-encryption-details?view=aspnetcore-10.0) con el conjunto verificado de claves no revocadas. Rechaza cabeceras desconocidas y resultados de claves revocadas. El framework autentica y descifra los datos. Revalidar la cabecera al actualizar el runtime.

**Procedimiento de recuperación para ensayar en S11**

1. Detener las escrituras, conservar la evidencia y mantener cerrado el editor. Guardar el registro y todos los XML, incluidas las revocaciones, en la copia cifrada. Custodiar aparte el inventario vigente y los protectores.
2. Restaurar en una carpeta aislada. Contrastar con la referencia actual obtenida del custodio independiente. Rechazar cualquier diferencia, incluida una copia anterior a una revocación. No aceptar una referencia aportada por la misma copia. Si falta la referencia actual, mantener el bloqueo.
3. Comprobar con los protectores correspondientes que los datos vigentes se descifran y que los revocados se rechazan. No registrar los datos de prueba ni los secretos. Resolver los indicadores de bloqueo únicamente tras revisar la causa y autorizar la recuperación. Una restauración histórica de SQLite exige invalidar sesiones y revisar permisos conforme a ARQ-02 antes de reabrir.

**Límite de confianza.** Dos rutas separadas pueden compartir volumen, permisos y administrador. Una identidad capaz de reemplazar también el inventario puede suplantar el conjunto. Si ambos indicadores son inaccesibles y los archivos originales reaparecen tras reiniciar, el inventario por sí solo no prueba que existió el incidente. S11 debe verificar una autoridad independiente con control de versiones, protección contra retrocesos y un bloqueo externo al proceso antes de habilitar la recuperación operativa.

### T07-F1 · Contraseñas e intentos fallidos

[EditorialPassword](../Backend/Features/Authentication/EditorialPassword.cs) valida de 15 a 128 puntos de código Unicode, admite espacios y repeticiones y conserva el texto sin recortar ni truncar. Las nuevas cuentas se crean con bloqueo habilitado. Una cuenta administrativa con LockoutEnabled desactivado no puede iniciar sesión. Comprobar este atributo al aprovisionar y recuperar cuentas.

[EditorialLogin](../Backend/Features/Authentication/EditorialLogin.cs) usa el verificador de Identity antes de tomar el bloqueo de escritura. Si no corresponde verificar el hash real usa un hash sintético en memoria con las mismas opciones. El rechazo intenta completar al menos 200 ms desde el inicio de la comprobación, con espera asíncrona fuera de la transacción. Es una mitigación local de diferencias de coste. El tiempo total depende también de CPU, colas, almacenamiento y transporte.

Tras un fallo se inicia una transacción de escritura SQLite y se recarga la cuenta. Si cambió la identidad, el sello o la elegibilidad, se descarta el resultado anterior. AccessFailedAsync cuenta fallos consecutivos sin ventana temporal. El quinto establece un bloqueo de 15 minutos y reinicia el contador. Los rechazos durante el bloqueo no lo prolongan. Al expirar comienza otro ciclo. En el acceso correcto se comprueba de nuevo el bloqueo y se confirma el reinicio del contador en la misma transacción que el alta de sesión. El bloqueo por intentos no modifica el SecurityStamp.

El proveedor reintenta contención BUSY/LOCKED dentro del límite SQLite existente de cinco segundos por comando. No se repite un incremento ni se reenvía una operación de resultado incierto tras un fallo de commit. Los errores de persistencia se traducen a indisponibilidad.

### T07-F2 · Control de solicitudes de login

[LoginLimits](../Backend/Features/Authentication/LoginLimits.cs) aplica el middleware Rate Limiting de ASP.NET Core solo al endpoint marcado de inicio de sesión, después de los controles de transporte y anillo. [LoginWindows](../Backend/Features/Authentication/LoginWindows.cs) administra una ventana de FixedWindowRateLimiter por dirección, con diez permisos, sin cola ni temporizador individual. Cada ventana comienza al primer intento y dura 60 segundos de reloj monotónico. Al vencer se elimina en la próxima solicitud. El control externo del vencimiento permite informar del tiempo restante. Dos ventanas contiguas admiten una ráfaga de hasta veinte solicitudes en su frontera.

Límite local inicial de 4.096 direcciones. Si se alcanza, una dirección nueva recibe 429 hasta el primer vencimiento y las cuotas activas se conservan. La memoria puede mantenerse asignada hasta el siguiente login. ConcurrencyLimiter admite dos solicitudes sin cola desde antes de leer la cookie hasta finalizar la verificación, incluida la actualización de intentos. Se libera antes de la espera asíncrona de F1 y del alta de sesión. Ante salida anticipada, error o cancelación se libera al abandonar el middleware. Los límites son por proceso. Reiniciar borra las cuotas por IP y deja intacto Identity en SQLite.

La fuente es RemoteIpAddress. Se normaliza la representación binaria, se unifica IPv4 mapeada en IPv6 y se comparte una cuota de reserva si falta la dirección. Por defecto no se procesan encabezados reenviados. Authentication:TrustedProxies admite una lista de IP explícitas. Solo para login y desde un par autorizado se acepta un salto de X-Forwarded-For, el situado más a la derecha. Nunca se toma HTTPS de X-Forwarded-Proto. Se rechaza la activación automática de reenvío. Vite local puede compartir cuota de loopback.

En S11 verificar la lista de pares, saneamiento de encabezados en el proxy, TLS hasta Kestrel, exclusión pública de ready, redes compartidas, número de procesos y límites de transporte para cuerpos lentos. Medir CPU, memoria retenida, latencia y comportamiento de la web pública con tráfico representativo. La saturación distribuida puede ocupar las dos plazas o la tabla de direcciones y afectar a otros inicios. Mantener disponible la recuperación de ARQ-05.

### Alta inicial por consola privada · T07-G1

Con autorización para la instalación, ejecutar desde el directorio de la API publicada `dotnet BakedWithLove.Api.dll --provision-admin` en una terminal local privada, sin redirecciones, grabación ni transcripción. Es un modo de ejecución independiente que termina sin iniciar HTTP. El arranque normal no crea usuarios.

1. El responsable comprueba fuera de la aplicación la identidad del titular, los dos canales de ARQ-05, el entorno efectivo, la ruta absoluta explícita `Storage:DatabasePath` y la correspondencia de esa base con la instalación. El esquema no vincula la base a un entorno. Usar SQLite ya migrada en WAL y el anillo e inventario de ARQ-04 con la identidad del servicio. El comando no migra ni inicializa claves.
2. Confirmar el identificador exacto mostrado (por ejemplo `BakedWithLove.Testing`), escribir el usuario del titular dos veces y autorizar literalmente `edit publish availability`. Si hay dudas, cancelar con Esc. La repetición evita errores de tecleo y requiere comprobación humana de titularidad.
3. El titular introduce y repite en privado su contraseña conforme a F1. Toda entrada está oculta. No usar argumentos, variables, portapapeles, archivos ni automatización de entrada. El operador custodia la terminal sin observar el teclado ni dar acceso al shell. La consola presupone un equipo y operador confiables. No protege contra captura privilegiada, volcados de memoria o un administrador del sistema hostil.
4. Salida 0 indica confirmación. Ante salida distinta de cero o interrupción verificar el estado antes de reintentar. Cualquier usuario previo o revisión histórica impide el alta. Escalar a conciliación si hay autores pendientes. No borrar usuarios, editar atribuciones ni usar este comando como recuperación.

AUT-08 queda como objetivo para G3 y S11. G1 no habilita sesiones remotas. La restricción del acceso físico y de terminales remotas corresponde al sistema operativo. Pendientes el aislamiento del titular en G3 y la comprobación operativa de permisos, restauración y Linux en S11.

### ARQ-05 · Recuperación del acceso administrativo

**Implementación en S7 y simulacro en S11 antes del acceso de S12.** Para un único administrador se adopta recuperación asistida, sin registro público ni nuevo endpoint. Al dar de alta a Daniel, acordar con el titular dos vías independientes de verificación y un responsable operativo autorizado. No usar los datos provisionales de la demo.

1. Registrar solicitud y motivo. Verificar la identidad por los canales previamente acordados. Ante discrepancias suspender el trámite, sin revelar si existe la cuenta. Limitar intentos y registrar el resultado sin secretos.
2. El operador autorizado inicia en consola privada un restablecimiento mediante Identity. Entregar por canal verificado un código de un solo uso, vinculado al usuario, con vigencia máxima de 15 minutos. Daniel introduce el código y su nueva contraseña en una sesión privada supervisada sin exponerla al operador. No guardar secretos en registros, historial de comandos ni tickets.
3. Tras el cambio, invalidar códigos anteriores y todas las sesiones mediante ARQ-02. Mantener permisos y estado de la cuenta. Si la cuenta estaba desactivada, exigir revisión independiente para reactivarla. Avisar al titular y exigir inicio de sesión ordinario.
4. Si se pierden ambos canales, escalar a verificación documentada de titularidad con BakedWithLove. No usar cuentas universales, contraseñas predeterminadas ni modificaciones manuales de tablas.

**Aceptación.** Un código vencido, repetido o de otra cuenta no funciona. Verificar que el restablecimiento válido elimina el acceso con la contraseña y las cookies anteriores, no concede permisos adicionales y deja constancia sin credenciales. Ensayar también la falta de un canal confirmado y la cuenta desactivada.

Referencia de [OWASP para recuperación de cuentas](https://cheatsheetseries.owasp.org/cheatsheets/Forgot_Password_Cheat_Sheet.html).

#### Alcance interno de T07-G2

`AdministrativeRecovery` ofrece emisión, revocación y restablecimiento a la consola privada de G3. No se publica por HTTP. La verificación de identidad, la entrega y la entrada privada quedan fuera del servicio. Ninguna transacción espera interacción humana, red ni mensajería. El código se devuelve una vez en memoria tras confirmar la emisión. Si se pierde, volver a verificar la autorización y emitir otro. No registrar entradas, resultados secretos ni objetos de Identity.

El proveedor específico de Identity solo acepta el propósito de restablecimiento y la cuenta preparada en un ámbito nuevo. La [fila de recuperación](MODELO-DATOS.md#recuperación-administrativa-t07-g2) se lee bajo la transacción de escritura de SQLite. Un fallo al confirmar impide declarar éxito o entregar un código. Si el resultado es incierto, detener el trámite y verificar el estado antes de reintentar. La indisponibilidad criptográfica impide operar.

Identity valida F1, sustituye el hash y renueva el sello. Se exige una contraseña distinta a la actual. La verificación local de reutilización y el hash se ejecutan dentro de la transacción. La misma confirmación elimina la recuperación, reinicia el contador de login, retira el bloqueo temporal y revoca las sesiones del titular. Conserva identidad, estado, permisos y atribuciones. No se emiten cookies. Una cuenta desactivada sigue sin poder entrar.

#### Procedimiento local de T07-G3

El alta y la recuperación se ejecutan fuera del servidor HTTP. La [consolidación de T07](SPRINT-07.md#t07-h--consolidación-técnica-local) separa las garantías probadas en Windows de las comprobaciones de escrituras en S8 y de operación en S11.

**Verificación independiente.** El responsable autorizado consulta el registro de titularidad acordado durante el alta. Contrasta la solicitud mediante dos canales ya registrados con controles de acceso independientes. Por ejemplo, llamar al número preacordado y solicitar confirmación por una segunda vía que no dependa del mismo dispositivo o cuenta. Iniciar ambos contactos desde el registro previo, sin usar datos propuestos durante la solicitud. Confirmar en ambos la identidad, el negocio y la petición concreta. Ante discrepancia, canal perdido o dependencia común, detener la emisión y escalar conforme a ARQ-05. Registrar responsable, hora, referencia del trámite y resultado sin secretos ni datos personales en logs. Escribir `DOS CANALES` solo confirma la declaración del operador. El software no verifica esos contactos.

**Terminal.** Usar una consola privada local sin grabación, transcripción, redirección o captura de pantalla. Comprobar la instalación, identidad del servicio, base absoluta ya migrada en WAL y protección de ARQ-04. Cada comando admite un único argumento de modo. No pasar datos por argumentos, archivos, variables ni portapapeles.

| Responsable | Comando desde la API publicada | Procedimiento |
|---|---|---|
| Operador | `dotnet BakedWithLove.Api.dll --issue-recovery` | Tras la verificación, repetir el entorno y el usuario, declarar ambos canales y confirmar con `EMITIR`. Se sustituye inmediatamente cualquier código previo. Entregar el código por la vía verificada y pulsar una tecla para ocultarlo. |
| Titular | `dotnet BakedWithLove.Api.dll --recover-password` | En un proceso nuevo, introducir personalmente usuario, código, contraseña nueva y repetición. El operador se aparta del teclado y la pantalla. El último Enter confirma. La aplicación termina sin iniciar sesión. |
| Operador | `dotnet BakedWithLove.Api.dll --revoke-recovery` | Ante abandono o entrega incierta, confirmar entorno y usuario y escribir `REVOCAR`. Afecta al código vigente de esa cuenta. Coordinar para evitar revocar una emisión posterior. |

Esc o Ctrl+C durante la entrada y antes de confirmar cancelan sin enviar la operación. Una vez emitido, ocultar el código no revoca la fila. Ante salida 1 o interrupción durante la confirmación, comprobar el estado antes de reintentar. Salida 0 indica operación confirmada. Tras un cambio correcto, avisar por un canal independiente y exigir un login ordinario.

**Límites.** El titular solo debe interactuar con el proceso de cambio ya iniciado, sin control del shell al terminar. La separación es funcional. La aplicación no impone roles del sistema operativo a quien pueda lanzar comandos, no distingue por sí sola una terminal local de una remota y no impide que un operador que conoce el código intente usarlo. Limpiar la pantalla no garantiza borrar el historial de la terminal. No habilitar atención remota ni entregar un shell al titular. AUT-08, aislamiento efectivo, permisos del host, custodia de registros y Linux siguen pendientes de S11.

### Sustitución progresiva de la maqueta

1. En S7 acordar los DTO y trasladar los casos de [horarios](../Frontend/tests/unit/horarios.test.ts) y [productos](../Frontend/tests/unit/productos.test.ts) a ejemplos equivalentes de C#. Usar datos sintéticos aislados mientras falten fichas aprobadas.
2. En S8 exponer la carta publicada. Separar la revisión editorial de la versión de disponibilidad. Exigir autorización en toda operación privada. Probar antes de conectar el navegador.
3. En S9 sustituir menuPreview y la clasificación provisional de MenuGroups mediante un adaptador de lectura. El servidor entrega la categoría, las asignaciones y la franja real. React conserva la selección manual, el formato COP y los estados de carga y error. Cambiar a la fuente comercial de forma explícita. No mezclar ejemplos locales con datos reales.
4. Reemplazar watchActiveSlot en el flujo comercial por actualizaciones de la API al recuperar visibilidad y al vencer el intervalo entre asOf y nextChangeAt. Usar tiempo transcurrido para no depender de la hora civil del visitante. Una respuesta antigua no debe sobrescribir otra más reciente. Descartar solicitudes superadas y comparar sequence y asOf.
5. En S10 conectar galería, contacto e historia a publicaciones verificadas. Eliminar módulos de demostración del flujo comercial tras comprobar equivalencia. Mantener las pruebas del selector manual y del visor. El desarrollo adicional del editor institucional requiere estimar su impacto antes de comprometer presupuesto.

### Pruebas que condicionan la integración

| Sprint | Evidencia esperada |
|---|---|
| S7 | Crear base vacía con migraciones y verificar claves foráneas. Comprobar sesión, autorización, antifalsificación, límites de fecha colombiana, cortes y rechazo de excepciones contradictorias. |
| S8 | Dos conexiones a la misma base temporal. Un borrador privado no altera la lectura pública. Un conflicto en el segundo producto revierte el primero. Repetir una operación confirmada no duplica cambios. Restaurar contenido conserva agotados. |
| S9 | Playwright en dos contextos. Editar precio en un equipo y agotar desde otro. Publicar y confirmar que solo cambia el precio y que se mantiene la selección manual. |
| S10 | Rechazar fotos inválidas sin perder la anterior. Una retirada oculta también la foto vinculada. No filtrar canales ocultos ni imágenes de borradores a la vista pública. |
| S11–S12 | Probar copia pública atrasada, caída de API y restauración de base y archivos. Daniel debe poder revisar, publicar y deshacer desde sus dispositivos. |

En S7 incorporar dotnet test en GitHub Actions tras crear el proyecto de pruebas y actualizar la compilación de CI. Mantener los controles existentes. No se considera implementado ningún endpoint comercial por figurar en este plan.

## Pruebas en navegador

El segundo servidor de Playwright usa Vite en 5186 para sustituir en memoria servicios opcionales o datos de carta durante los ensayos de consentimiento y franja vacía. La compilación pública no incluye esas simulaciones. Las reglas comerciales se prueban aparte con Vitest en Node mediante npm.cmd run test:unit.

La [suite de Inicio](../Frontend/tests/inicio.spec.ts) usa @playwright/test como dependencia de desarrollo. Ejecuta el build de producción con Vite Preview en el puerto 4173. Playwright inicia y detiene el servidor. El cliente compilado no incluye el navegador ni el código de pruebas. Consultar el [README](../README.md#pruebas-locales) para instalar Chromium y ejecutar las mismas comprobaciones en Windows.

## Controles desde la raíz

```powershell
npm.cmd --prefix Frontend run lint
npm.cmd --prefix Frontend run build
dotnet build Backend -c Release
```

Para probar el proxy con los servidores activos, ejecutar en otra terminal.

```powershell
foreach ($port in 5080, 5173) {
    $r = Invoke-WebRequest "http://127.0.0.1:$port/api/health" -UseBasicParsing
    if ($r.StatusCode -ne 200 -or ($r.Content | ConvertFrom-Json).status -ne 'ok') {
        throw "Falló la comprobación en $port"
    }
}
```

## Persistencia · S7 T06

[Program.cs](../Backend/Program.cs) registra un [contexto por ámbito](../Backend/Data/BakedWithLoveDbContext.cs). Microsoft.EntityFrameworkCore.Sqlite 10.0.16 incorpora el proveedor y Microsoft.EntityFrameworkCore.Design 10.0.16 se mantiene privado para las herramientas. SDK 10.0.404 y [CLI local](../.config/dotnet-tools.json) dotnet-ef 10.0.16 desde T06-D. El arranque no inicializa el esquema ni ejecuta migraciones. El endpoint de vida no resuelve el contexto.

[SqliteStorage](../Backend/Data/SqliteStorage.cs) toma Storage:DatabasePath o la variable Storage__DatabasePath. La ruta debe ser absoluta. Por defecto utiliza BakedWithLove/bakedwithlove.db bajo LocalApplicationData. El operador deberá preparar el directorio local persistente con permisos para el proceso y los archivos auxiliares antes del primer uso. El volumen del alojamiento queda por verificar antes del despliegue. No almacenar la base bajo la raíz pública, en el repositorio ni en un volumen de red.

| Ámbito | Configuración verificada |
|---|---|
| Archivo | Las conexiones de trabajo exigen WAL y lo activan si hace falta. La comprobación de existencia de EF anterior a la migración abre en solo lectura y omite la configuración de escritura. |
| Conexión | Caché privada, sin pooling. Activar Foreign Keys en la cadena y synchronous=FULL al abrir. Verificar valores 1 y 2 respectivamente tanto en apertura síncrona como asíncrona. |
| Comandos | DefaultTimeout de Microsoft.Data.Sqlite y CommandTimeout de EF de 5 segundos. Incluye comandos implícitos del proveedor. Es un límite de espera del proveedor ante contención, independiente del PRAGMA busy_timeout nativo y del plazo HTTP. |

Las [pruebas de configuración](../Backend.Tests/Data/SqliteSettingsTests.cs) distinguen una escritura con token vencido (DbUpdateConcurrencyException) de un segundo escritor bloqueado (SqliteException, SQLITE_BUSY 5). SQLITE_LOCKED 6 también indica contención y puede requerir revisar el uso de la conexión. No traducir todo DbUpdateException a conflicto. En S8 una versión obsoleta corresponde a 409, la contención agotada a 503 y las restricciones se clasifican según la causa. No reintentar operaciones de negocio a ciegas. [Errores y tiempos de espera del proveedor](https://learn.microsoft.com/en-us/dotnet/standard/data/sqlite/database-errors).

### Disponibilidad y almacenamiento de fotos en T06-E

Consultar [las sondas](API-CONTRACTS.md#arq-07--vida-y-disponibilidad) directamente desde el host. El proxy de Vite es local. En producción bloquear /api/ready en el proxy público. La sonda abre SQLite en solo lectura, sin migrar ni crear la base. Desde T07-B4 obtiene una sola vez los identificadores de migración del ensamblado mediante GetMigrations y las columnas mapeadas del modelo EF, sin conexión a la base operativa.

En cada solicitud, una transacción de lectura diferida compara todos los MigrationId en orden ordinal, sin admitir ausencias ni identificadores adicionales. Comprueba mediante sqlite_schema y pragma_table_xinfo las tablas y columnas del catálogo e Identity, incluidas las calculadas, y las columnas del historial. SiteState debe tener una única fila con Id 1 y Sequence entero no negativo. Una base sin cuentas ni publicaciones puede estar lista. El control no exige que coincida la versión de herramienta ProductVersion ni sustituye las pruebas de índices, restricciones y disparadores de B3.

SQLite espera hasta un segundo por contención en la sonda. El límite HTTP de dos segundos acota la espera de la respuesta. Una operación síncrona de disco ya iniciada puede terminar después. Usar almacenamiento local.

Sin Storage:PhotosPath la sonda omite fotos. Para habilitarlas, preparar una raíz privada absoluta en un volumen persistente fuera del repositorio y de la raíz web. Crear cuatro subdirectorios y dar a la cuenta de la API permisos de lectura, creación y eliminación. Ejemplo de preparación en PowerShell para desarrollo, tras comprobar que se trata del volumen deseado.

```powershell
$env:Storage__PhotosPath = Join-Path $env:LOCALAPPDATA 'BakedWithLove/photos'
foreach ($folder in 'normalized', 'thumbnails', 'full', 'temporary') {
    New-Item -ItemType Directory -Force -Path (Join-Path $env:Storage__PhotosPath $folder)
}
```

Se reservan para copias normalizadas, miniaturas, derivados completos y trabajo temporal, respectivamente. La sonda crea un archivo aleatorio exclusivo de un byte por directorio, lo lee y lo elimina al cerrar. Si falta un directorio devuelve 503 sin recrearlo. En S10 quedarán la carga, el saneamiento y la entrega autorizada. Validar el volumen real en S11.

### PER-09 · Procedimiento de respaldo con WAL

1. Reservar una ventana de respaldo. Suspender escrituras, cambios de esquema y purga de fotos. Conservar disponibles las lecturas. Identificar revisión y secuencia de referencia.
2. Abrir origen y destino separados. Crear una copia nueva mediante [SqliteConnection.BackupDatabase](https://learn.microsoft.com/en-us/dotnet/standard/data/sqlite/backup). Con WAL activo puede haber transacciones confirmadas fuera del archivo principal. Nunca copiar solo el .db en uso. Un checkpoint por sí solo tampoco impide cambios posteriores.
3. Con la copia cerrada, incluir las fotos de todas las revisiones recuperables y borradores, un manifiesto con secuencia e integridad de archivos y las claves protegidas según ARQ-04 cuando existan. Mantener el protector separado. Reanudar escrituras tras asegurar la copia coherente. Cifrar y transferir a almacenamiento independiente sin sustituir el último respaldo verificado.
4. Restaurar en directorio aislado y vacío, sin reutilizar archivos -wal o -shm del servidor. Verificar integrity_check = ok, foreign_key_check sin filas, punteros, versiones, existencias, referencias y archivos. Registrar el tiempo de recuperación antes de aceptar la copia.
5. Mantener el acceso administrativo cerrado y detener los escritores. Validar también el anillo, inventario y protectores. Contrastar identidades, estado, permisos y autores con evidencia independiente posterior al respaldo. Si falta evidencia o hay discrepancias sin resolver, mantener el bloqueo.
6. Sin servidor atendiendo solicitudes, conciliar los permisos autorizados, eliminar las sesiones y recuperaciones restauradas y renovar los sellos de todas las cuentas en una transacción. Verificar la confirmación, la integridad y las referencias históricas. Ante fallo, revertir y no reabrir. La consola del titular carece de una operación masiva.
7. Una copia puede recuperar hashes de contraseñas ya sustituidas. Antes de reabrir, mantener inhabilitadas las cuentas dudosas y renovar credenciales afectadas mediante verificación independiente. Probar en aislamiento el rechazo de códigos, cookies y contraseñas antiguas, el login ordinario y los permisos efectivos. Documentar evidencia sin secretos y obtener aprobación del responsable. El ensayo sintético de G3 no habilita la reapertura operativa de S11.

El [ensayo de T06-F](../Backend.Tests/Data/SqliteBackupTests.cs) desactiva el checkpoint automático en la conexión temporal y confirma una publicación con datos en WAL. Tras BackupDatabase se cierra el destino y se restaura solo la copia cerrada en otra carpeta. Se comprueban integridad, FK, historial de migraciones, secuencia, revisión, existencias, metadatos de foto y protección contra borrado. Quedan para S11 los archivos reales, claves, cifrado, permisos del volumen definitivo y tiempos de recuperación. [Guía de copia de SQLite](https://www.sqlite.org/backup.html).

### Preparar la base de desarrollo

En Windows, detener los servidores y abrir PowerShell 7 en la raíz del repositorio con la cuenta que ejecutará la API. Usar un volumen NTFS privado y local. Para una instalación nueva de Development, definir estas variables de proceso. Repetir solo este bloque de configuración en futuras terminales.

```powershell
$env:DOTNET_ENVIRONMENT = 'Development'
$env:ASPNETCORE_ENVIRONMENT = 'Development'
$env:DOTNET_GENERATE_ASPNET_CERTIFICATE = 'false'
$root = Join-Path $env:LOCALAPPDATA 'BakedWithLove-Dev'
$env:Storage__DatabasePath = Join-Path $root 'Database\bakedwithlove.db'
$env:DataProtection__KeysPath = Join-Path $root 'DataProtection'
$env:DataProtection__TrustPath = Join-Path $root 'Trust'
```

Solo con autorización de primera instalación, comprobar que el destino esté libre. Crear la raíz con acceso exclusivo para la cuenta actual y herencia hacia sus archivos y carpetas. Si ya existe cualquier parte de la instalación, detenerse y revisar su estado. En Windows dejar sin definir los certificados de Data Protection y usar DPAPI con la misma cuenta y perfil.

```powershell
$ErrorActionPreference = 'Stop'
if (Test-Path -LiteralPath $root) { throw 'Ya existe el destino. Revisar la instalación.' }
$sid = [Security.Principal.WindowsIdentity]::GetCurrent().User
$acl = [Security.AccessControl.DirectorySecurity]::new()
$acl.SetAccessRuleProtection($true, $false)
$acl.AddAccessRule([Security.AccessControl.FileSystemAccessRule]::new(
    $sid, 'FullControl', 'ContainerInherit,ObjectInherit', 'None', 'Allow'))
[IO.FileSystemAclExtensions]::Create([IO.DirectoryInfo]::new($root), $acl)
$folders = @(
    (Split-Path $env:Storage__DatabasePath)
    (Join-Path $env:DataProtection__KeysPath 'Development\Keys')
    $env:DataProtection__TrustPath
)
New-Item -ItemType Directory -Path $folders | Out-Null
```

Restaurar las herramientas y los paquetes si faltan. Compilar y comprobar el modelo antes de crear la base. Aplicar explícitamente las cuatro migraciones vigentes hasta `AddCommercialOperations`. Detenerse en `AddAdministrativeIdentity` omite las sesiones y las operaciones comerciales. [StorageReadiness](../Backend/Data/StorageReadiness.cs) exige el historial exacto.

```powershell
dotnet tool restore
if ($LASTEXITCODE) { throw 'Falló la restauración de herramientas.' }
dotnet restore Backend
if ($LASTEXITCODE) { throw 'Falló la restauración del backend.' }
dotnet build Backend --no-restore
if ($LASTEXITCODE) { throw 'Falló la compilación.' }
dotnet tool run dotnet-ef -- migrations has-pending-model-changes --project Backend --no-build
if ($LASTEXITCODE) { throw 'Revisar el modelo antes de continuar.' }
if (Test-Path -LiteralPath $env:Storage__DatabasePath) { throw 'Ya existe la base.' }
dotnet tool run dotnet-ef -- database update 20261221011527_AddCommercialOperations --project Backend --no-build
if ($LASTEXITCODE) { throw 'Revisar la migración antes de continuar.' }
```

La aplicación no llama a EnsureCreated ni a Migrate. En bases existentes usar un destino de migración revisado para ese entorno. Volver a la versión cero elimina las tablas y su contenido. Reservar esa comprobación para las pruebas desechables de [T06-D](SPRINT-07.md). Una base detenida en T06 devuelve 503 en esta versión. Si contiene revisiones, la migración de Identity rechazará los autores sin conciliar. Consultar SEG-18 antes de planificar su actualización.

### Entorno local de Development en Windows

**Primera instalación (ENV-01).** Tras la [preparación de SQLite](#preparar-la-base-de-desarrollo), comprobar el historial de las cuatro migraciones, `PRAGMA integrity_check` y `PRAGMA foreign_key_check`. Con los servidores detenidos, conservar las variables anteriores y usar una consola privada independiente de PowerShell 7. Ejecutar la API compilada con `--provision-data-protection` y, una vez verificada la inicialización, con `--provision-admin` en otra invocación. Confirmar interactivamente `BakedWithLove.Development` e introducir los datos del administrador sintético únicamente en la consola. La [protección mediante DPAPI](#arq-04--claves-de-aspnet-core-data-protection) depende de la cuenta y el perfil de Windows. No repetir estas operaciones al reiniciar.

**HTTPS (ENV-02).** Bajo `%LOCALAPPDATA%`, el directorio privado `BakedWithLove-Dev-TLS` contiene la autoridad pública local `ca.crt`, el certificado `localhost.crt` con SAN IP `127.0.0.1` y su clave `localhost.key`. Se mantienen separados del anillo y del inventario de Data Protection. Vite valida Kestrel con la autoridad local. La confianza del navegador se limita al perfil `BakedWithLove-Dev-Firefox`, sin cambiar el almacén de Windows. Ante una caducidad o cambio de huella, revisar ENV-02 antes de continuar. No aceptar excepciones del navegador.

**Uso cotidiano.** Las dos utilidades de `%LOCALAPPDATA%\BakedWithLove-Dev\Tools` son locales y externas al repositorio. Un clon no las instala y ninguna constituye un procedimiento de despliegue productivo.

1. En PowerShell 7.4 o posterior, iniciar el entorno desde cualquier carpeta.

   ```powershell
   & "$env:LOCALAPPDATA\BakedWithLove-Dev\Tools\Start-BakedWithLove.ps1"
   ```

   El lanzador comprueba rutas, permisos, marcadores de protección y material TLS, configura Development y las rutas aisladas para el proceso e invoca `dev.ps1 -TlsDirectory`. El script del repositorio comprueba dependencias y puertos y supervisa Kestrel (5444) y Vite (5443). Si los puertos están ocupados, comprobar si ya existe una ejecución.

2. Cuando ambos servidores estén listos, abrir la carta desde otra consola con el perfil dedicado.

   ```powershell
   & "$env:LOCALAPPDATA\BakedWithLove-Dev\Tools\Start-BakedWithLove.ps1" -Abrir
   ```

   Si el perfil ya está abierto, visitar `https://127.0.0.1:5443/#carta` en esa ventana. Usar `https://127.0.0.1:5443/admin` en el mismo perfil para acceder al panel.

3. Para detener ambos servidores, pulsar **Ctrl+C** en la consola de arranque.

**Primera publicación sintética (ENV-03).** Solo para una instalación vacía autorizada o para recuperar la misma intención desde su registro privado, con los servidores en marcha, ejecutar en una consola interactiva independiente el siguiente comando. En el entorno aceptado la carta ya está publicada.

```powershell
& "$env:LOCALAPPDATA\BakedWithLove-Dev\Tools\Publish-SyntheticMenu.ps1"
```

La utilidad usa las API de Kestrel en `https://127.0.0.1:5444`, comprueba sesión, antiforgery y permisos `edit` y `publish`, y encadena diez altas con la versión confirmada de cada paso. Revisar la vista previa y escribir `PUBLICAR 10` solo para autorizar esa versión. Cancelar conserva el borrador. Comprobar el resultado del cierre de sesión.

Ante una interrupción, conservar `Tools\ENV-03.json` y repetir el comando con el mismo autor. El registro guarda las solicitudes comerciales, sus identificadores y el estado de recuperación. Las credenciales, cookies y tokens permanecen en memoria. Se consulta primero el recibo pendiente. Un 404 exige reconciliar el estado antes de reutilizar el identificador y cuerpo originales. Ante un borrador ajeno o una publicación inesperada, detenerse y revisar sin descartar ni duplicar contenido.
