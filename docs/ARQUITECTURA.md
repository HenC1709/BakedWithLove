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

Las políticas evalúan una identidad ya autenticada. Siguen pendientes la emisión de esa identidad, la comprobación de IsActive y la revocación de ARQ-02. El registro de servicios no aprovisiona usuarios ni expone rutas de autenticación.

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

### ARQ-05 · Recuperación del acceso administrativo

**Implementación en S7 y simulacro en S11 antes del acceso de S12.** Para un único administrador se adopta recuperación asistida, sin registro público ni nuevo endpoint. Al dar de alta a Daniel, acordar con el titular dos vías independientes de verificación y un responsable operativo autorizado. No usar los datos provisionales de la demo.

1. Registrar solicitud y motivo. Verificar la identidad por los canales previamente acordados. Ante discrepancias suspender el trámite, sin revelar si existe la cuenta. Limitar intentos y registrar el resultado sin secretos.
2. El operador autorizado inicia en consola privada un restablecimiento mediante Identity. Entregar por canal verificado un código de un solo uso, vinculado al usuario, con vigencia propuesta de 15 minutos. Daniel introduce el código y su nueva contraseña en una sesión privada supervisada sin exponerla al operador. No guardar secretos en registros, historial de comandos ni tickets.
3. Tras el cambio, invalidar códigos anteriores y todas las sesiones mediante ARQ-02. Mantener permisos y estado de la cuenta. Si la cuenta estaba desactivada, exigir revisión independiente para reactivarla. Avisar al titular y exigir inicio de sesión ordinario.
4. Si se pierden ambos canales, escalar a verificación documentada de titularidad con BakedWithLove. No usar cuentas universales, contraseñas predeterminadas ni modificaciones manuales de tablas.

**Aceptación.** Un código vencido, repetido o de otra cuenta no funciona. Verificar que el restablecimiento válido elimina el acceso con la contraseña y las cookies anteriores, no concede permisos adicionales y deja constancia sin credenciales. Ensayar también la falta de un canal confirmado y la cuenta desactivada.

Referencia de [OWASP para recuperación de cuentas](https://cheatsheetseries.owasp.org/cheatsheets/Forgot_Password_Cheat_Sheet.html).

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
4. Restaurar en directorio aislado y vacío, sin reutilizar archivos -wal o -shm del servidor. Verificar integrity_check = ok, foreign_key_check sin filas, punteros, versiones, existencias, referencias y archivos. Verificar permisos e invalidar sesiones si se recuperó una base anterior. Registrar el tiempo de recuperación antes de aceptar la copia.

El [ensayo de T06-F](../Backend.Tests/Data/SqliteBackupTests.cs) desactiva el checkpoint automático en la conexión temporal y confirma una publicación con datos en WAL. Tras BackupDatabase se cierra el destino y se restaura solo la copia cerrada en otra carpeta. Se comprueban integridad, FK, historial de migraciones, secuencia, revisión, existencias, metadatos de foto y protección contra borrado. Quedan para S11 los archivos reales, claves, cifrado, permisos del volumen definitivo y tiempos de recuperación. [Guía de copia de SQLite](https://www.sqlite.org/backup.html).

### Preparar la base de desarrollo

Desde la raíz en PowerShell, restaurar las herramientas y comprobar el modelo sin aplicar la migración.

```powershell
dotnet tool restore
dotnet restore Backend
dotnet tool run dotnet-ef -- migrations has-pending-model-changes --project Backend
```

Solo cuando se autorice crear la base de desarrollo, usar una carpeta local con permisos de escritura para la cuenta de la API. La siguiente receta usa la ruta predeterminada de Windows. Verificar primero que el destino y la configuración sean los previstos. Si ya existe una base, detenerse y revisar su historial y respaldo.

```powershell
$folder = Join-Path $env:LOCALAPPDATA 'BakedWithLove'
$database = Join-Path $folder 'bakedwithlove.db'
if (Test-Path -LiteralPath $database) { throw 'Ya existe una base. Revisar antes de continuar.' }
New-Item -ItemType Directory -Path $folder -Force -ErrorAction Stop | Out-Null
$env:Storage__DatabasePath = $database
dotnet tool run dotnet-ef -- database update AddAdministrativeIdentity --project Backend
```

La aplicación no llama a EnsureCreated ni a Migrate. En bases existentes usar un destino de migración revisado para ese entorno. Volver a la versión cero elimina las tablas y su contenido. Reservar esa comprobación para las pruebas desechables de [T06-D](SPRINT-07.md). Una base detenida en T06 devuelve 503 en esta versión. Si contiene revisiones, la migración de Identity rechazará los autores sin conciliar. Consultar SEG-18 antes de planificar su actualización.
