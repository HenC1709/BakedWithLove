# Sprint 7 · Datos y acceso editorial

[Estado consolidado de T07-H, riesgos e inventario](#t07-h--consolidación-técnica-local)

Inicio técnico el 14 de diciembre de 2026. La aprobación comercial del 13 de diciembre cubre la demo visual y el paso a S7. Henry autorizó comenzar por T01 y T02 del [roadmap](ROADMAP.md). Se mantiene el acceso de prueba previsto para S12.

## T01 · Inventario comercial

Objetivo y alcance. Distinguir reglas utilizables, datos ilustrativos y material pendiente antes de diseñar los contratos. Depende del [cierre de S6](SPRINT-06.md), la respuesta de Daniel al PDF y los [requisitos de gestión](GESTION-CARTA.md).

Aceptación. Conciliar los 13 nombres y sus franjas con la maqueta, comprobar las siete jornadas y los cortes, identificar los precios autorizados y registrar pendientes y evidencia de CI. Para cada dato pendiente se indica qué impide publicar.

### Carta

La estimación de 45 fichas comprende 8 desayunos, 6 postres matutinos, 10 almuerzos, 9 postres de tarde y 12 bebidas. Las 13 fichas de la [selección inicial](../Frontend/src/data/shared-products.ts) ya están dentro de ese total. Una asignación horaria no determina la categoría.

| Franjas confirmadas | Selección preliminar | Fichas |
|---|---|---:|
| Mañana, mediodía y tarde | Cheesecake de frutos rojos, Brownie artesanal, Espresso, Cappuccino, Latte, Limonada natural, Té frío, Agua mineral | 8 |
| Mañana y tarde | Croissant de mantequilla, Tarta de zanahoria, Galletas de chocolate, Chocolate caliente | 4 |
| Mediodía y tarde | Frappé de café | 1 |

Hay 12 coincidencias de mañana, 9 de mediodía y 13 de tarde. Daniel debe confirmar el listado final, incluidos los almuerzos, la categoría por ficha, las descripciones breves, las fotos y el estado inicial. Registrar ingredientes, alérgenos y opciones dietéticas solo con información revisada.

**Precios finales verificados: 0.** El valor de 14 500 COP del cheesecake y los estados del cheesecake y el latte son [ejemplos de la maqueta](../Frontend/src/data/menu-preview.ts). Ninguno se importa. Daniel debe confirmar el precio final entero en COP, impuestos incluidos, de cada ficha antes de publicarla. Un dato ausente queda pendiente, nunca se convierte automáticamente en cero. Las pruebas usarán datos sintéticos aislados.

### Horarios confirmados

[Horario semanal](../Frontend/src/data/business-hours.ts) en America/Bogota. Lunes cerrado, martes a jueves 08:00–19:00, viernes y sábado 08:00–20:00 y domingo 09:00–18:00. La mañana empieza al abrir, el mediodía a las 11:30 y la tarde a las 15:00. El instante de cierre queda fuera del servicio. No hay fechas excepcionales autorizadas para cargar. Los ejemplos festivos solo sirven para pruebas.

### Prioridades recibidas por escrito

| Prioridad | Decisión y condición de entrega |
|---|---|
| Alta | Mantener precio visible y agotados legibles en todas sus franjas. Daniel debe poder buscar, consultar, agotar y reactivar uno o varios productos desde el teléfono sin republicar, incluso con un borrador abierto. |
| Alta | Diferenciar el horario excepcional del habitual y recuperar la semana normal al cambiar de fecha. Mantener la consulta completa al cerrar y respetar el filtro manual. |
| Alta | Daniel confirmará dirección y canales antes de habilitarlos. Reemplazar las cuatro referencias de [galería](../Frontend/src/data/gallery.ts) por imágenes propias autorizadas. |
| Media | Daniel seleccionará seis fotos familiares para 2021–2026. Conservar la cronología, el reconocimiento a Laura y la visión 2030 como aspiración. |
| Baja | Evaluar una foto para la portada cuando haya material definitivo. Sin rediseño en este bloque. |

Solo Daniel publica inicialmente. En computador necesita edición de fichas, precios y fotos, borrador, comparación y publicación. Antes del alta real se acordarán canales de recuperación y custodia de claves. Estimar cualquier coste adicional antes de solicitar autorización. Siguen fuera los pedidos, pagos, reservas y estadísticas. Los documentos legales requieren revisión profesional.

### Seguimiento de S6

La [CI corregida](INC-S6-001.md) pasó. Falta comprobar los ocho adjuntos de CLS en un intento que incluya la subida y confirmar la protección de main. El material pendiente no bloquea los contratos ni las pruebas aisladas.

**Resultado T01.** Inventario conciliado el 14 de diciembre. Comprobación con Node de los 13 identificadores únicos, sus asignaciones, las tres cantidades por franja, el único precio de muestra y la semana con ambos cortes. Sigue pendiente la verificación comercial de precios cuando Daniel facilite la carta.

## T02 · Contratos de la Minimal API

Objetivo y alcance. Definir qué recibe y devuelve cada operación antes de modelar entidades. Depende de T01 y de las decisiones ARQ-01 a ARQ-08. El catálogo API-CONTRACTS.md fija las rutas y [API-DTO.md](API-DTO.md) detalla las estructuras, los permisos y los casos de error.

| Criterio de aceptación | Resolución documental |
|---|---|
| Distinguir una fecha especial sin alterar el horario habitual | WeeklyDay conserva la semana. SpecialDay determina today.isExceptional. Verificar apertura excepcional, cierre temprano, cierre completo, cambio de corte y vuelta al horario habitual. |
| Separar edición y existencias | ProductEntry y ProductSlot dependen de la revisión. Availability tiene versión propia. El alta usa initialAvailability. Un lote desde el teléfono comprueba stockVersion y conserva draftVersion. |
| Evitar publicar información privada | Galería y sitio solo devuelven referencias autorizadas. Borradores, sesiones y operaciones privadas requieren los permisos definidos. |
| Distinguir ausencia, conflicto y fallo | Selección vacía 200, revisión desactualizada 409, excepción inválida 422 y ausencia de publicación válida 503. |

**Resultado T02.** Se analizaron cinco ejemplos JSON y 27 filas de método y ruta sin duplicados exactos, incluida la variante con filtro. Se cotejaron la semana, el próximo cambio de servicio, los identificadores del conflicto, el incremento de versiones del lote y su secuencia. Los cinco instantes del ejemplo de excepciones dieron los resultados esperados con getActiveSlot tras adaptar la lista al mapa que usa React.

La comprobación puntual en Node necesitó resolver las importaciones locales sin extensión como .ts durante esa ejecución. No se cambió la configuración del proyecto. En Frontend, npm.cmd run test:unit pasó 41/41. Se verificaron los enlaces locales y git diff --check, con avisos de conversión LF a CRLF. Solo cambió documentación. No se repitieron build, lint ni E2E. La integración con HTTP, SQLite y permisos queda por probar durante la implementación.

**Avance del bloque A.** T01 y T02 documentadas y verificadas con las salvedades anteriores. Al terminar ese bloque quedaban pendientes T03 a T08. El único endpoint implementado sigue siendo GET /api/health.

## T03 · Productos y franjas

Partiendo de T02, modelar una sola [ficha](../Backend/Features/Catalog/ProductEntry.cs) por producto en cada revisión. Aceptar varias franjas distintas y preservar la identidad al editar. Exigir categoría válida y al menos una franja. Permitir texto y precio pendientes hasta validar la publicación. Guardar pesos enteros no negativos. No se ha establecido una regla comercial que prohíba un cero explícito.

[Seis pruebas](../Backend.Tests/Catalog/ProductEntryTests.cs) superadas en Release. Muestra sintética de 13 fichas y 34 asignaciones, distribución 12/9/13, copia inmutable de franjas, incógnitas dietéticas, valores inválidos y rechazo de publicación incompleta. El conjunto representa la relación lógica. La tabla de unión corresponde a T06.

El proyecto de pruebas separado usa xUnit 2.9.3, el adaptador Visual Studio 3.1.5 para descubrir los casos y Microsoft.NET.Test.Sdk 18.5.1 para dotnet test. Sin dependencias nuevas en la API. La primera restauración no pudo leer NuGet.Config en el entorno aislado y pasó al repetirla con acceso autorizado. VSTest avisó de que usaría un directorio temporal privado para sus artefactos.

## T04 · Disponibilidad y revisiones

Con la ficha de T03, separar los cambios de [disponibilidad](../Backend/Features/Availability/Availability.cs) de la [edición](../Backend/Features/Publishing/MenuDraft.cs). Validar versión de borrador y revisión base al preparar la [instantánea](../Backend/Features/Publishing/MenuRevision.cs). Solo las altas incluidas generan existencias nuevas. Retirar una ficha publicada conserva su historial y existencias. Un alta retirada antes de publicarse no crea existencias ni entra en la instantánea.

[Cinco casos adicionales](../Backend.Tests/Publishing/MenuRevisionTests.cs), 11/11 en Release. Verificados agotado compartido, edición aislada, restauración de precio con disponibilidad vigente, retirada, conflictos de versión y rechazo de una ficha incompleta sin aplicar altas parciales. La preparación devuelve la instantánea y las altas por separado. No cambia la publicación activa. La capa de aplicación deberá facilitar las existencias reales, incluidas las de retirados. T06 y S8 deberán verificar persistencia y confirmación atómica entre conexiones.

## T05 · Jornadas y excepciones

Usar las franjas de T03 y el contrato T02 para determinar fecha, jornada efectiva, apertura, franja y próximo cambio UTC. El [calendario](../Backend/Features/Scheduling/BusinessSchedule.cs) admite semanas completas y excepciones por fecha. Regular reproduce el horario confirmado sin precargar fechas de ejemplo. El [día efectivo](../Backend/Features/Scheduling/ServiceDay.cs) conserva la marca de excepción aunque el establecimiento ya haya cerrado. Se calcula con un solo instante de TimeProvider y no modifica existencias.

[Pruebas de servicio](../Backend.Tests/Scheduling/BusinessScheduleTests.cs) y [rechazo de horarios inválidos](../Backend.Tests/Scheduling/InvalidScheduleTests.cs). Pasaron los 45 casos nuevos. Incluyen apertura inclusiva y cierre exclusivo, ambos cortes, lunes excepcional, cierre anticipado y completo, retorno al horario habitual, cambio de año colombiano, día repetido, fecha imposible y cortes incompatibles. Un cambio de jornada devuelve la próxima medianoche si no hay otro evento anterior. Una fecha duplicada identifica el segundo índice antes de sobrescribir datos.

## Validación local del bloque B · 14 de diciembre de 2026

- [Instrucciones de Windows](../README.md#backend). Compilación Release del proyecto de pruebas y su referencia a la API con advertencias como errores, cero errores y cero advertencias del compilador. xUnit 56/56, sin omisiones. Persistió el aviso de directorio temporal del ejecutor descrito en T03.
- dotnet format whitespace --verify-no-changes --no-restore en ambos proyectos, sin diferencias. GET /api/health en 5087 respondió 200 con status ok. Vitest 41/41.
- El frontend no cambió. No se repitieron Playwright, ESLint ni la compilación web. CI remota pendiente. Las pruebas de xUnit se añadirán al flujo en T08.
- T01 a T05 completas en su alcance técnico. No se han creado migraciones, cuentas ni rutas comerciales. Falta guardar el modelo y verificar restricciones reales en T06, proteger el acceso en T07 e integrar las pruebas HTTP en T08.

## T06 · Persistencia · cierre técnico A a F

Alcance aprobado el 14 de diciembre de 2026 tras el commit 26c2951. A configura EF Core 10 y verifica SQLite. B fija las relaciones y protege el historial. Dependen del dominio y contratos anteriores. El [modelo relacional](MODELO-DATOS.md) recoge restricciones, índices y eliminaciones. La [arquitectura](ARQUITECTURA.md) detalla conexión y respaldo con WAL.

| ID | Prioridad | Criterio | Responsable | Estado | Evidencia |
|---|---|---|---|---|---|
| PER-01 | Alta | Única fila de SiteState | B, D, F | Resuelta | MigratedStateRemainsUnique y OnlyTechnicalRowsExistAndStateCannotBeDuplicatedOrRemoved verifican la semilla y rechazan otra fila, reemplazo y borrado. |
| PER-02 | Alta | Borrados explícitos | B, F | Resuelta | MigratedDeleteRulesMatchEveryModelRelationship compara las 12 FK físicas y sus reglas con EF, incluida la clave compuesta. Se ejercitan cascadas y rechazos. |
| PER-03 | Alta | Inmutabilidad de revisiones publicadas | B, D, F | Resuelta | Los 20 disparadores coinciden con el modelo. Se rechazan mutaciones por SQL y EF en revisiones, fichas, horarios y fotos después de migrar. |
| PER-04 | Alta | Reconstrucción fiel del dominio | C, F | Resuelta | Las [seis pruebas de reconstrucción](../Backend.Tests/Data/RevisionRoundTripTests.cs) usan la migración y validan versiones, identidades, horarios e invariantes. |
| PER-05 | Alta | Incremento atómico de Sequence | B, E, F | Resuelta | [Cuatro escritores y rollback](../Backend.Tests/Data/PublicSequenceTests.cs) sobre esquema migrado. La integración con publicaciones e idempotencia corresponde a S8. |
| PER-06 | Alta | Configuración efectiva por archivo, conexión y comando | A, E, F | Resuelta | [EmptyFileMigrationPreservesPolicyOnNewConnections](../Backend.Tests/Data/SqliteSettingsTests.cs) verifica dos aperturas posteriores. Se mantiene la distinción entre token vencido y SQLITE_BUSY. |
| PER-07 | Media | Evitar entidades duplicadas | B | Resuelta | Revisión del modelo. Se reutilizan Availability, WeeklyDay y SpecialDay. La ficha relacional permite reconstruir el conjunto inmutable de franjas. |
| PER-08 | Media | Justificar índices | B, F | Parcial | [CatalogQueriesUseThePlannedIndexes](../Backend.Tests/Data/RelationalSchemaTests.cs) comprueba los ocho índices con consultas de referencia. Pendiente contrastar con las consultas y volúmenes de S8. |
| PER-09 | Alta | Respaldo consistente con WAL | A, F, S11 | Parcial | [Recuperación desde WAL](../Backend.Tests/Data/SqliteBackupTests.cs) verificada para SQLite. Falta el ensayo operativo del conjunto completo en S11. |

### Evidencias de A y B

- [Configuración](../Backend.Tests/Data/SqliteSettingsTests.cs) y [esquema](../Backend.Tests/Data/RelationalSchemaTests.cs). Archivos SQLite temporales independientes, sin migración, credenciales ni contenido comercial. El modelo solo aporta SiteState y tres códigos de franja. Las filas sintéticas de las pruebas se eliminan con su directorio temporal.
- Restauración autorizada desde NuGet tras la restricción de red en el entorno aislado. En A pasaron 58 pruebas, las 56 originales y dos de configuración. En B se añadieron un contraste de concurrencia y siete pruebas de esquema. Resultado final 66/66, sin omisiones. El aviso no bloqueante de VSTest sobre el directorio temporal se mantiene.
- Se corrigieron advertencias de nulabilidad del conversor, el formato de los inicializadores de prueba y un INSERT OR REPLACE del ensayo que incluía por error una columna calculada. La prueba corregida exige el código de rechazo del disparador.
- Release con -warnaserror sin advertencias ni errores, dotnet format whitespace en ambos proyectos y GET /api/health correcto en 5087. No se ejecutó CI remota ni la suite web. No se introdujeron rutas comerciales ni se modificó el frontend.

### T06-C · Reconstrucción del dominio

Objetivo tras aprobar A/B. Demostrar que cerrar el contexto y abrir otro sobre el mismo archivo conserva los datos sin generar identificadores nuevos ni contar la lectura como una edición. El [mapeo](../Backend/Data/RevisionMapping.cs) prepara filas y reconstruye fichas y horarios. No llama a SaveChanges, no activa publicaciones y no crea transacciones comerciales.

- Borrador con dos fichas y tres ediciones. Se preservan orden, campos opcionales, referencia de foto, franjas, precio cero frente a precio desconocido y disponibilidad inicial. Tras reabrir, la edición con versión anterior falla y la vigente incrementa una vez.
- Historial de prueba con dos revisiones y una restauración. Se distinguen revisión base y origen restaurado, estado retirado, metadatos UTC y versión operativa del producto agotado. Se rechaza leer borradores como publicaciones y viceversa.
- Horario con cortes propios, apertura extraordinaria, cierre y sustitución parcial. Se comparan reglas originales, campos heredados y servicio efectivo en cuatro fechas.
- Tres pruebas negativas rechazan fichas sin franja, altas sin disponibilidad inicial y publicaciones sin precio. Las inconsistencias se simulan exclusivamente en archivos de prueba.

Validación local del 14 de diciembre de 2026. Release con -warnaserror sin advertencias ni errores. xUnit 72/72, incluidas las 66 pruebas previas, sin omisiones. Formato de ambos proyectos y GET /api/health en 5087 correctos. Persiste el aviso no bloqueante de VSTest sobre el directorio temporal. Sin cambios web ni ejecución remota.

### T06-D · Primera migración

Objetivo tras aprobar C. Reproducir el esquema y las protecciones sin depender de la configuración futura del dominio. La [migración inicial](../Backend/Data/Migrations/20261215013445_InitialCatalogPersistence.cs) se generó con el CLI local. Se inspeccionaron los scripts de avance y reversión y se probaron con [SQLite temporal mediante el migrador de EF](../Backend.Tests/Data/MigrationTests.cs). No se aplicó ningún cambio a una base persistente de desarrollo o producción.

| Criterio | Estado | Evidencia |
|---|---|---|
| MIG-01 | Resuelta | Manifiesto local 10.0.16, misma versión que el proveedor y Design. Tras ubicar el manifiesto en .config fue necesario ejecutar dotnet tool restore. Herramienta global intacta. |
| MIG-02 | Resuelta | Up instala 20 disparadores después de las semillas. LatestMigratedGuardsMatchTheModel compara el SQL instalado con las reglas actuales. |
| MIG-03 | Resuelta | Down elimina protecciones y tablas por dependencia. DownAndUpRebuildTheInitialSchemaInADisposableFile verifica retorno a cero y reconstrucción. La reversión elimina datos. |
| MIG-04 | Parcial | Directorio temporal aislado por prueba y [procedimiento de desarrollo](ARQUITECTURA.md#preparar-la-base-de-desarrollo). Pendiente validar los permisos del volumen definitivo. |
| MIG-05 | Resuelta | Diez tablas propias, doce FK, ocho índices explícitos, fila única de estado y tres franjas. Sin catálogo inicial. integrity_check correcto, foreign_key_check vacío, WAL, FULL y FK activas. |
| MIG-06 | Resuelta | Tres aplicaciones sobre el mismo archivo conservan una única entrada de historial y un borrador sintético con su versión y disponibilidad inicial. |
| MIG-07 | Resuelta | El arranque sigue sin migrar automáticamente. Salud independiente de la base. |
| MIG-08 | Resuelta | El snapshot coincide con el modelo según xUnit y migrations has-pending-model-changes. Repetir las pruebas tras cambios futuros y revisar las reconstrucciones de SQLite. |

Resultado local del 14 de diciembre de 2026. Compilación Release con advertencias como errores, 81/81 pruebas xUnit (72 previas y 9 de migración), formato de ambos proyectos y GET /api/health en 5087 correctos. Persiste el aviso de directorio temporal de VSTest. No se ejecutaron la CI remota ni las pruebas del frontend.

### T06-E · Concurrencia, transacciones, fotos y disponibilidad

Objetivo y dependencias. Verificar PER-05 y ARQ-03 sobre la migración de D, preparar el almacenamiento privado y comprobar ARQ-07 sin afectar a la demo ni a la base del operador.

| Criterio | Evidencia local |
|---|---|
| Secuencia y reversión | [Cinco pruebas](../Backend.Tests/Data/PublicSequenceTests.cs). Cuatro conexiones sobre el mismo archivo confirmaron 1, 2, 3 y 4. Un fallo posterior al incremento revirtió fila y contador. Se comprobaron el límite de Int64, la transacción obligatoria, el rechazo de ediciones pendientes y la recarga del token. |
| Lectura consistente | Una transacción diferida conservó la secuencia anterior y el conjunto vacío mientras otra conexión confirmaba una fila. Al cerrarla se observaron juntos la fila y el nuevo contador. |
| Vida y disponibilidad | [Tres pruebas](../Backend.Tests/Data/StorageReadinessTests.cs). Kestrel mantuvo /api/health en 200. /api/ready pasó de 503 a 200 tras migrar sin reiniciar y a 503 al faltar una tabla. También se verificaron corrupción, ruta relativa, acceso remoto y recuperación del volumen sin archivos residuales. |
| Alcance | [Configuración de fotos](ARQUITECTURA.md#disponibilidad-y-almacenamiento-de-fotos-en-t06-e) opcional hasta habilitar el volumen. Sin carga de imágenes ni operaciones comerciales. |

Incidencias. La apertura de existencia de EF intentaba activar WAL sobre un archivo vacío en solo lectura y SQLite devolvía el código 8. El interceptor ahora distingue esa apertura de una conexión de trabajo. Se corrigió el arranque de Kestrel de prueba y se compartió el registro de rutas con Program tras una advertencia AD0001 del analizador. Ningún analizador se desactivó.

Validación local. Release con -warnaserror, cero advertencias y errores. xUnit 89/89, incluidas las 81 anteriores, sin omisiones. Formato de ambos proyectos y Test-ApiHealth en 5087 correctos. Persiste el aviso informativo de VSTest sobre el directorio temporal. Sin CI remota ni pruebas web. Solo se migraron archivos temporales.

### T06-F · Cierre de persistencia · 15 de diciembre de 2026

Objetivo y aceptación. Conservar las 89 pruebas de A–E, ejecutar las comprobaciones relacionales y de reconstrucción con SQLite migrado y verificar la configuración tras abrir un archivo vacío. Las tablas PER y MIG recogen los resultados. «Resuelta» se limita al criterio técnico actual. «Parcial» identifica evidencia local con validación posterior pendiente.

- [Esquema](../Backend.Tests/Data/RelationalSchemaTests.cs), reconstrucción y conflicto de escritura ahora usan Migrate en archivos temporales. Las pruebas de D siguen fijando la migración inicial para comprobar su reversión. El resto usa la última versión disponible.
- Tras migrar un archivo vacío, las aperturas síncrona y asíncrona conservan WAL, FK activas, FULL, caché privada, pooling desactivado y timeout de cinco segundos en conexión, comando y EF.
- [Prueba HTTP](../Backend.Tests/Data/StorageReadinessTests.cs) del [contrato ARQ-07](API-CONTRACTS.md#arq-07--vida-y-disponibilidad). La ruta local GET /api/ready responde 200 con el esquema válido. GET /api/health/ready devuelve 404.
- Incidencias del ensayo. Se completó la descripción de la ficha sintética que el dominio rechazó al reconstruirla. El plan de búsqueda combinada eligió la clave primaria de ProductSlots. Se verificaron por separado ambas consultas sin forzar un índice. La herramienta local requirió restauración con acceso a NuGet.Config fuera del entorno aislado.

Validación local. 93/93 pruebas xUnit, cuatro nuevas y ninguna omitida. Release con advertencias como errores, formato de ambos proyectos y Test-ApiHealth en 5087 correctos. El CLI 10.0.16 confirmó que el modelo coincide con el snapshot. Persiste el aviso de VSTest sobre el directorio temporal. Sin CI remota ni pruebas web.

**Pendientes fuera de T06.** Revisar índices de las relaciones futuras en T07, retención y consultas comerciales en S8, archivos fotográficos en S10 y volumen, permisos y restauración operativa en S11. No se modificó la base persistente.

## T07-A · Modelo de Identity y políticas · 15 de diciembre de 2026

Objetivo tras el cierre local de T06. Integrar Identity en el contexto aprobado y verificar autoría, índices y permisos independientes. Alcance local limitado al modelo y al registro de servicios. La [arquitectura](ARQUITECTURA.md) recoge el registro y el [modelo de datos](MODELO-DATOS.md#identity-y-autoría-en-t07-a) detalla los índices.

- [Seis casos nuevos](../Backend.Tests/Authentication/EditorialIdentityTests.cs) comprueban la resolución de UserManager sin roles, la inactividad inicial, las claves TEXT, la protección de autoría, los índices y las tres políticas. Prueban que un permiso no habilita los demás y que un rol homónimo o una identidad anónima no bastan. Solo se utilizaron identidades sintéticas en memoria.
- Las 93 pruebas de T06 conservan su cobertura sobre la migración inicial en archivos temporales. La prueba de esquema contrasta FK y borrados con el snapshot de T06. [La prueba de diferencias](../Backend.Tests/Data/MigrationTests.cs) exige exactamente las cuatro tablas, cinco índices y la FK de autoría previstos. No se desactivaron advertencias de EF. El modelo actual tiene cambios pendientes por diseño.
- Antes de cerrar la futura T07-B, recuperar la comprobación de igualdad completa del snapshot, probar el esquema más reciente además del histórico, revisar los disparadores de Revisions, conciliar autores y actualizar la versión esperada de /api/ready. No se generó migración en A.

### Observaciones adicionales del Senior Developer

| ID | Prioridad | Responsable | Estado y criterio de aceptación |
|---|---|---|---|
| SEG-13 | Media | T07-E | Pendiente de validación comercial de AUT-06. Cerrar globalmente desconectaría computador y teléfono. Acordar el alcance del cierre antes de implementarlo y verificar ambos dispositivos. |
| SEG-14 | Alta | T07-G | G2 implementa el código temporal interno y G3 separa los comandos locales. Pendientes en S11 el aislamiento del titular, la restricción del shell y el transporte de AUT-08. |
| SEG-15 | Alta | T07-F | Pendiente. Comprobar uniformidad de estado, cuerpo y cabeceras para credenciales incorrectas y cuentas inexistentes, desactivadas o bloqueadas. Comparar tiempos con pruebas específicas y mitigar diferencias que permitan identificar cuentas. |

### Validación local de T07-A

El entorno aislado denegó el acceso a NuGet.Config y la revisión automática rechazó inicialmente la restauración. Tras autorización expresa se ejecutó dotnet restore Backend.Tests. Release con -warnaserror sin errores ni advertencias. xUnit 99/99 sin omisiones, formato de ambos proyectos y GET /api/health en 5087 correctos. Persiste el aviso informativo de VSTest sobre el directorio temporal. La CI remota continúa pendiente. No se configuraron cookies ni Data Protection, no se crearon cuentas y no se inició T07-B.

## T07-B1 · Generación e inspección SQL · 15 de diciembre de 2026

**Solo para revisión. No ejecutar los scripts de B1.** EF Core 10.0.16 generó [AddAdministrativeIdentity](../Backend/Data/Migrations/20261216002831_AddAdministrativeIdentity.cs), su Designer y el snapshot. Se conservaron sin editar el [avance](sql/T07-B1/AddAdministrativeIdentity.Up.sql) y la [reversión](sql/T07-B1/AddAdministrativeIdentity.Down.sql) entre T06 y B1. Los números de línea corresponden a esos archivos. Los efectos descritos se deducen del SQL, sin aplicarlo.

| Fase | Up | Down |
|---|---|---|
| Primera transacción | 1–83. Crea Identity, índices y copia de Revisions. | 1–36. Elimina Identity y el índice de autor antes de crear la copia sin la FK. |
| Sustitución | FK desactivadas en 85, transacción 87–92, reactivadas en 94. | FK desactivadas en 38, transacción 40–45, reactivadas en 47. |
| Índices e historial | 96–107. Índices. Inserción en historial en 109–110 fuera del bloque. | 49–58. Índices. Borrado del historial en 60–61 fuera del bloque. |

Ambas copias omiten DraftKey en el INSERT y conservan su expresión, los cinco CHECK y las dos FK autorreferentes. El índice único parcial del borrador solo se restablece en la tercera transacción. Up crea IX_Revisions_AuthorId dos veces, en 48 sobre la tabla antigua y en 97 sobre la nueva. La primera creación es redundante. Las tres FK dependientes de Identity usan CASCADE y la autoría usa NO ACTION implícito.

| ID | Prioridad | Seguimiento | Evidencia y corrección necesaria |
|---|---|---|---|
| SEG-16 | Crítica | Abierta · B2/B3 | Tres confirmaciones separadas e historial fuera de ellas. Una interrupción puede dejar una copia intermedia, índices ausentes o historial desfasado. Diseñar un cambio atómico con control del historial o un procedimiento recuperable probado. Verificar FK en la conexión, ejecutar foreign_key_check con rechazo ante filas y ensayar fallos entre fases. |
| SEG-17 | Alta | Abierta · B2/B3 | Down 2–8 elimina claims, logins, tokens y usuarios. Con FK activas y autores referenciados, DROP TABLE AspNetUsers puede fallar en 8. Retirar primero la FK reconstruyendo Revisions, proteger los datos administrativos con un respaldo recuperable y evitar una reversión destructiva sin autorización. |
| SEG-18 | Alta | Abierta · B2/B3 | Up no valida autores antes de tocar Revisions. AspNetUsers se crea vacía. Con FK activas la copia 79–81 rechazaría autores sin cuenta después del índice de 48. Sin FK activas no hay rechazo garantizado. Exigir comprobación bloqueante al inicio de Up bajo exclusión de escritores, antes de todo DDL sobre Revisions. Sin identidades verificadas, rechazar cualquier revisión de T06. Con conciliación autorizada, exigir coincidencia exacta de todos los AuthorId antes de continuar. |

**SEG-01 y SEG-11 siguen abiertos.** Ningún script gestiona disparadores. DROP TABLE elimina los tres de Revisions. Otros quince referencian la tabla y pueden impedir el renombrado de la copia. Retirar y reinstalar el conjunto versionado de veinte dentro de la operación protegida y comparar definiciones y comportamiento. Los dos restantes protegen inserción y borrado de SiteState. SEG-02 queda pendiente de validación física. SEG-09 se reserva para B4. Referencias sobre [DROP TABLE y FK](https://www.sqlite.org/foreignkeys.html) y [reconstrucción de tablas](https://www.sqlite.org/lang_altertable.html#making_other_kinds_of_table_schema_changes).

Release antes y después de generar, sin errores ni advertencias. El CLI confirmó la coincidencia del modelo y el snapshot. SHA-256 de InitialCatalogPersistence y su Designer sin cambios, también verificados contra 6a7cf5e. No se ejecutaron migraciones ni pruebas sobre bases. La prueba transitoria de T07-A que esperaba diez diferencias ya no corresponde al nuevo snapshot. Su adaptación y las pruebas de integración quedan fuera de B1.

## T07-B2 · Reconstrucción transaccional · 15 de diciembre de 2026

**Revisión estática. Aplicación pendiente de autorización.** [Up corregido](sql/T07-B2/AddAdministrativeIdentity.Up.sql) y [Down corregido](sql/T07-B2/AddAdministrativeIdentity.Down.sql). Los dos scripts de B1 se conservan como evidencia. [La migración](../Backend/Data/Migrations/20261216002831_AddAdministrativeIdentity.cs) delega la [reconstrucción](../Backend/Data/Migrations/20261216002831_AddAdministrativeIdentity.Rebuild.cs) y congela [los disparadores de esta versión](../Backend/Data/Migrations/20261216002831_AddAdministrativeIdentity.Guards.cs).

| Riesgo | Prioridad | Control implementado y verificación pendiente |
|---|---|---|
| SEG-16 | Crítica | Cada script tiene una transacción. La primera escritura crea la tabla de control en main y reserva el escritor antes de leer autores. En B3 verificar contención e interrupciones al copiar, sustituir y restaurar. |
| SEG-17 | Alta | **Down destruye cuentas, permisos, asociaciones y tokens.** Reconstruye Revisions sin la FK antes de eliminar Identity (283–289). Requiere autorización y respaldo recuperable del conjunto administrativo. Reaplicar Up no recupera esas cuentas. |
| SEG-18 | Alta | Up 61–64 exige una cuenta para cada AuthorId antes de retirar el primer disparador (87). AspNetUsers nace vacía. Toda base T06 con revisiones se rechaza hasta contar con un procedimiento autorizado de conciliación. No se reasigna autoría. |
| SEG-19 | Crítica | El cambio físico y el historial se confirman juntos. Up inserta el historial en 352–353 y confirma en 355. Down lo retira en 298–299 y confirma en 301. Pendiente comprobar ambos estados después de interrumpir el proceso. |
| SEG-20 | Alta | Ningún script desactiva FK. Se exige foreign_keys=1 y se evalúa pragma_foreign_key_check antes y después. Las conexiones de trabajo ya usan Foreign Keys=True y Pooling=False. En B3 provocar un fallo, descartar la conexión y comprobar la siguiente apertura. |

Los controles insertan NULL en una columna NOT NULL con INSERT OR ROLLBACK solo si detectan un fallo. Así una referencia inválida aborta la transacción. Las definiciones de T06 se retiran por nombre, se rechazan disparadores adicionales en las tablas afectadas y se reinstalan las veinte protecciones. Las seis copias temporales conservan Revisions, SiteState, ProductEntries, ProductSlots, WeeklyDays y SpecialDays. Se desvinculan los punteros y se vacían primero las filas dependientes para evitar cascadas. La restauración conserva la secuencia y copia las revisiones en una sentencia, con sus dos relaciones históricas, cinco CHECK y DraftKey calculada. Se comparan las seis tablas en ambos sentidos mediante EXCEPT antes de eliminar las copias. Reservar espacio para temporales y WAL. El índice de autor se crea una sola vez en Up.

### Recuperación ante fallo o interrupción

1. Mantener la API fuera de servicio y excluir otros escritores. Usar un ejecutor que se detenga ante el primer error y respete la transacción completa. No ejecutar fragmentos ni continuar tras un error. Ante fallo, revertir si la transacción sigue abierta y cerrar y descartar la conexión. Si se ha perdido la confirmación, tratar el resultado como desconocido.
2. Preservar los archivos y auxiliares WAL. Reabrir desde una conexión nueva sin pooling y con FK activas. Exigir foreign_keys=1, integrity_check=ok y foreign_key_check sin filas. Verificar ausencia de bwl_IdentityGuard en main. Si queda un bloqueo del migrador, comprobar primero que ningún proceso siga migrando.
3. Contrastar el historial y el esquema. T06 debe tener solo la inicial, 10 tablas propias, 8 índices explícitos, 12 FK y ninguna FK de autor. B2 debe tener ambas migraciones, 14 tablas propias, 13 índices y 16 FK, incluida la de autor. Comparar las 20 definiciones, las revisiones, sus autores, versiones, punteros, secuencia y datos dependientes con la referencia previa.
4. Si coincide el origen íntegro, corregir la causa y solicitar una nueva ejecución. Si coincide el destino íntegro, registrar la confirmación y evitar repetirla. Ante discrepancia o daño, mantener el servicio cerrado, restaurar un [respaldo consistente](ARQUITECTURA.md#per-09--procedimiento-de-respaldo-con-wal) en aislamiento y repetir los controles. No editar el historial para encubrir un fallo. Tras recuperar una base anterior, revisar accesos antes de reabrir.

**Evidencia local.** Release con advertencias como errores y formato correctos. EF 10.0.16 confirma que modelo y snapshot coinciden. Inspección de los límites, orden, controles e índices en los dos scripts y comparación textual de 20/20 definiciones por sentido contra el SQL inicial. SHA-256 intactos en B1, migración inicial y Designer. No se aplicó SQL ni se ejecutaron pruebas físicas. SEG-01, SEG-11 y SEG-16 a SEG-20 quedan pendientes de comprobación operativa. SEG-09 y la adaptación de las pruebas siguen fuera de B2.

## T07-B3 · Validación física en SQLite

### Sincronización y alcance

Antes de editar, HEAD a2e6ce1 compartía árbol con 0132aae. Su segundo padre 9729738 coincidía con las referencias locales main y origin/main. Sin conflictos en el índice. Los hashes de los 14 archivos modificados y 13 adicionales coincidían con stash@{0} (78ceefb) y su tercer padre. Se conservó el stash y no se consultó el remoto.

Los [35 casos de B3](../Backend.Tests/Data/IdentityMigrationTests.cs) utilizan archivos SQLite en directorios temporales independientes. La instalación limpia ejecuta Database.Migrate. Desde T06 se usan el migrador real de EF y los scripts exportados de B2 copiados al directorio de pruebas. Se ejecutan completos en el recorrido ordinario. Para inyectar datos o fallos se separan sentencias en puntos precisos del script o se interceptan comandos de EF. Los originales no cambian.

- [Catálogo](../Backend.Tests/Data/IdentityMigrationCatalog.cs). Dos publicaciones, borrador restaurado, dos autores, tres franjas, producto agotado con versión 9, semana, excepción, fotografía con comprobación de bytes y Sequence 42. Se comparan todas las filas de las diez tablas y se reconstruye el dominio tras reabrir. Solo en el ensayo se insertan cuentas sintéticas inactivas después de crear AspNetUsers y antes de comprobar la autoría.
- [Integridad](../Backend.Tests/Data/IdentityMigrationIntegrity.cs). T06 conserva 10 tablas propias, 8 índices y 12 FK. B2 presenta 14, 13 y 16 respectivamente. Se comprueban columnas, unicidad, índices parciales, políticas de borrado, integrity_check correcto, foreign_key_check vacío, WAL, FK activas, FULL, timeout de cinco segundos, caché privada y pooling desactivado.
- [Recuperación](../Backend.Tests/Data/IdentityMigrationRollback.cs). Interrupciones con las seis copias presentes, después de eliminar Revisions, durante la restauración de filas y durante la reinstalación de disparadores. El ejecutor de scripts revierte ante la excepción inyectada y EF gestiona su propia transacción. Otro disparador temporal fuerza ROLLBACK al escribir el historial. Se comparan esquema, historial, catálogo y, en Down, datos administrativos en la conexión original y al reabrir. Los 20 reintentos completaron la transición.

### Estado individual de riesgos de T07-B al cierre local

| Riesgo | Prioridad | Evidencia y límites |
|---|---|---|
| SEG-01 | Crítica | Verificado. Coinciden las 20 definiciones y se rechazan las 20 mutaciones protegidas tras Up, Down y reaplicación. |
| SEG-02 | Alta | Verificado. Los cinco índices nuevos aparecen en los planes de consulta. Se validan unicidad, DraftKey y los cinco CHECK de Revisions. |
| SEG-09 | Alta | Verificado localmente en B4 mediante la matriz HTTP. |
| SEG-11 | Alta | Verificado con autores sintéticos. Se conservan autoría, versiones, origen y restauración. Se impiden borrado del autor referenciado y autoría huérfana. |
| SEG-16 | Crítica | Validado solo ante 16 fallos controlados con reversión. No se ha demostrado recuperación tras terminación abrupta del proceso, caída del sistema ni corte eléctrico. |
| SEG-17 | Alta | Parcialmente resuelto. Down confirmado conserva el catálogo y elimina Identity. Cierre pendiente de un ensayo autorizado de respaldo, reversión y recuperación de cuentas y permisos. |
| SEG-18 | Alta | Parcialmente resuelto. Se verificaron el rechazo sin cambios persistentes, la exclusión de escritores y la conciliación sintética. Falta validar la correspondencia de autores históricos con cuentas reales antes de actualizar una base con revisiones. |
| SEG-19 | Crítica | Verificado en cuatro fallos de historial. Esquema e historial se recuperaron juntos sin bloqueo residual. |
| SEG-20 | Alta | Verificado. Una FK diferida inválida activa invalid_references. Se rechaza y descarta la conexión con FK desactivadas. La siguiente las exige. |
| SEG-21 | Alta | Verificado. Sin residuos bwl_* en main ni temp tras éxito o fallo. Alterar la copia temporal de Sequence activa catalog_changed y preserva el origen. |
| SEG-22 | Crítica | Verificado localmente con EF y los scripts Up y Down. El ejecutor externo debe detenerse y revertir al primer error. |

### Incidencias y resultado

La compilación inicial falló por una referencia transitiva a Identity ausente en los artefactos de pruebas. Se restauraron las dependencias aprobadas. La primera ejecución dio 94/99. Cinco pruebas comparaban T06 con el snapshot nuevo o esperaban diferencias ya incorporadas. Se separó el modelo histórico del Designer inicial, se conservaron las diez diferencias entre versiones y se exigió la igualdad actual del snapshot. El respaldo T06 tiene exactamente una migración pendiente. También se corrigió una colisión de nombres local en las pruebas nuevas.

Release con advertencias como errores, 134/134 pruebas sin omisiones y formato de ambos proyectos correctos. Persiste el aviso informativo de VSTest sobre el directorio temporal. Sin CI remota. Para repetir B3 tras restaurar dependencias, ejecutar `dotnet test Backend.Tests -c Release --no-restore --filter FullyQualifiedName~IdentityMigrationTests`.

## T07-B4 · Disponibilidad y regresiones

Objetivo y dependencia. Tras B3, la [sonda local](../Backend/Data/StorageReadiness.cs) contrasta el historial completo con el ensamblado y el esquema con el modelo EF. La [arquitectura](ARQUITECTURA.md#disponibilidad-y-almacenamiento-de-fotos-en-t06-e) describe los controles y los límites. El arranque y las sondas no crean bases ni aplican migraciones.

| Escenario comprobado con Kestrel y archivos temporales | /api/health | /api/ready |
|---|---|---|
| Archivo ausente, vacío, corrupto o bloqueado en exclusiva | 200 | 503 |
| Solo T06, sin historial, falta la inicial aunque esté la última, sustitución de un ID o migración posterior | 200 | 503 |
| Falta una tabla o columna del catálogo o de Identity | 200 | 503 |
| SiteState ausente o secuencia negativa | 200 | 503 |
| Volumen de fotos configurado e incompleto | 200 | 503 |
| Esquema vigente sin cuentas ni productos, dependencias disponibles | 200 | 200 |

[Pruebas de disponibilidad](../Backend.Tests/Data/StorageReadinessTests.cs). Se verificó recuperación sin reinicio tras migración explícita de prueba, restitución del archivo, liberación del bloqueo y preparación del volumen. Cuatro peticiones concurrentes no cambiaron data_version. La prueba de bloqueo exigió respuesta en dos segundos. Se conservan no-store, acceso local y respuesta genérica. SQLite se abre en solo lectura. El volumen fotográfico conserva la prueba de escritura y borrado temporal.

SEG-09 verificado localmente. SEG-16 se limita a fallos controlados. SEG-17 y SEG-18 siguen parciales hasta validar los procedimientos de respaldo, reversión y conciliación reales. Release sin advertencias ni errores, formato de ambos proyectos correcto y 151/151 pruebas sin omisiones (134 anteriores y 17 nuevas). Persiste el aviso informativo de VSTest sobre su directorio temporal. Sin CI remota.

## T07-B5 · Cierre técnico local de T07-B

El 15 de diciembre de 2026 se validó el commit 12b0cca sobre 1411baf. El árbol estaba limpio al iniciar. El cierre se limita a la migración de Identity, su reversión, la sonda de disponibilidad y las regresiones. No habilita el acceso administrativo ni autoriza el despliegue.

| Fase | Evidencia consolidada |
|---|---|
| B1 | Los [scripts originales](sql/T07-B1/) documentan los problemas de reconstrucción y se conservan solo para comparación. |
| B2 | El SQL emitido en memoria por EF 10.0.16 coincide con [Up](sql/T07-B2/AddAdministrativeIdentity.Up.sql) y [Down](sql/T07-B2/AddAdministrativeIdentity.Down.sql), normalizando finales de línea. Esquema e historial comparten una transacción. InitialCatalogPersistence y su Designer siguen idénticos a 6a7cf5e. |
| B3 | Pasaron de nuevo los 35 casos físicos. La cobertura incluye las dos vías de ejecución, 16 interrupciones controladas y cuatro fallos de historial, con verificación posterior y reintento. |
| B4 | Pasaron los 20 casos de disponibilidad, incluidos los 17 añadidos en B4. La sonda distingue una instalación sin usuarios de una base incompatible. |

### Regresión y alcance

- Backend en Release con SDK 10.0.404 y advertencias como errores. Cero errores y advertencias de compilación. xUnit 151/151 sin omisiones. Formato completo de ambos proyectos verificado sin cambios. GET /api/health respondió 200 en 5087. La comprobación del CLI y la prueba del snapshot descartan diferencias pendientes del modelo.
- Interfaz con lint, TypeScript y build de Vite correctos. Vitest 41/41 y Playwright 120/120 en Chromium en los cuatro anchos. Total local de 312 pruebas aprobadas.
- El aislamiento impidió localizar el CLI ya restaurado y el navegador de Playwright. Los 120 primeros intentos de navegador fallaron al lanzarlo. Se verificó la instalación existente y se repitió la suite completa con acceso a esa caché. No se instalaron dependencias ni cambiaron los controles de prueba. VSTest informó del uso de un directorio temporal privado y Node de la preferencia de FORCE_COLOR sobre NO_COLOR.
- **CI remota pendiente.** El [flujo actual](../.github/workflows/ci.yml) compila el backend y comprueba la ruta de vida. La ejecución de xUnit en CI sigue pendiente. Los resultados anteriores son locales.
- Las migraciones de prueba se limitaron a archivos desechables. Se conservaron el stash 78ceefb y .gitattributes. B5 solo actualiza este seguimiento y el modelo de datos. T07-C queda fuera del cierre.

## T07-C1 · Persistencia y cifrado inicial de Data Protection

El 17 de diciembre de 2026 se implementó la [configuración de ARQ-04](ARQUITECTURA.md#arq-04--claves-de-aspnet-core-data-protection). El arranque HTTP y el aprovisionamiento inicial son operaciones separadas. El repositorio XML del framework conserva las claves fuera de la publicación. Cada entorno tiene su propio directorio y nombre de aplicación.

### Trazabilidad de seguridad

Henry confirmó el significado de SEG-05 y SEG-08 al autorizar C1, a partir de la evaluación original de T07. Sigue pendiente recuperar la formulación documental exacta de ambos controles. Las dos primeras filas recogen el alcance confirmado.

| ID | Prioridad | Riesgo y evidencia de C1 |
|---|---|---|
| SEG-05 | Crítica | Persistencia sin protección adecuada en reposo. Se verificó la envoltura XML de DPAPI por usuario y de X.509 RSA sintético en Windows, el rechazo de una clave en claro y el fallo de descifrado sin certificado. Falta ejecutar en Linux y verificar los permisos del alojamiento. |
| SEG-08 | Crítica | Exposición de secretos o material criptográfico mediante configuración, repositorio, argumentos, registros o procedimientos administrativos. La aplicación recibe rutas, filtra la categoría de registros de Data Protection y usa mensajes genéricos. Se añadieron exclusiones preventivas en Git. Queda pendiente verificar custodia, permisos y registros efectivos en el despliegue. |
| SEG-23 | Crítica | Perder el anillo y el registro de inicialización simultáneamente no autoriza una instalación nueva. Se comprobó que el proveedor ordinario rechaza un almacén vacío antes y después de esa pérdida. Solo la operación interactiva autorizada puede iniciar la instalación desde la API. |
| SEG-24 | Alta | Sustitución silenciosa por un proveedor efímero o sin protección. Las configuraciones inválidas conservan un repositorio que deniega el acceso y deshabilitan la generación automática. Se verificó el rechazo de Protect y de escrituras en claro. |

### Evidencia local en Windows

- Release con advertencias como errores, sin errores ni advertencias. Formato de ambos proyectos correcto. xUnit 165/165 sin omisiones, 151 anteriores y [14 casos nuevos](../Backend.Tests/Authentication/DataProtectionTests.cs). Copias temporales, sin restaurar paquetes, con claves y certificados sintéticos.
- Se recrearon proveedores con otra raíz de publicación y se probó el aislamiento incluso compartiendo las claves con otro nombre de aplicación. La verificación de X.509 en Windows no valida la ejecución en Linux. Quedan pendientes el ensayo entre despliegues reales y las sesiones administrativas.
- [Prueba HTTP](../Backend.Tests/Data/StorageReadinessTests.cs) con protección sin configurar. La vida conservó 200 y la disponibilidad respondió 503, 200 y 503 según el estado de la base temporal. Test-ApiHealth confirmó 200 en el puerto 5087 con la API compilada.
- Sin ejecución del frontend ni CI remota. SEG-16 conserva el límite de 16 fallos controlados. SEG-17 y SEG-18 continúan pendientes. No se iniciaron C2, C3 ni T07-D.

## T07-C2 · Indisponibilidad y resistencia ante fallos

Se incorporó el [control privado de ARQ-04](ARQUITECTURA.md#arq-04--claves-de-aspnet-core-data-protection) sin rutas nuevas. El monitor funciona sin peticiones y deniega el uso de protectores ya cargados si el estado no es válido. Se mantienen los contratos de vida y disponibilidad pública.

| Riesgo | Evidencia local de C2 |
|---|---|
| SEG-05 | El gestor independiente vuelve a leer las claves protegidas. Se mantuvieron las pruebas físicas de C1 y se rechazaron un XML corrupto, archivos modificados y otra instalación válida que sustituyó a la activa. |
| SEG-08 | La prueba de arranque con XML corrupto comprobó el mensaje exacto y una única transición sin datos del archivo. La validación de custodia y registros del alojamiento continúa pendiente. |
| SEG-23 | La pérdida conjunta del registro y el anillo bloqueó el proveedor en ejecución. El gestor nativo tampoco pudo recrear las claves. El bloqueo persistió al reconstruir el proveedor cuando pudo guardarse el indicador. |
| SEG-24 | Los protectores ya creados y anidados rechazaron operaciones con estado inválido. Se conservó la prueba de C1 que rechaza configuraciones inválidas sin proveedor alternativo. |

Validación en Windows sobre copias temporales y material sintético. Release con advertencias como errores y formato de ambos proyectos correctos. xUnit 179/179 sin omisiones, las 165 anteriores y [14 casos de C2](../Backend.Tests/Authentication/DataProtectionFailures.cs). Test-ApiHealth respondió 200 en 5087. La prueba con servidor activo comprobó el bloqueo automático sin tráfico privado, vida 200 y disponibilidad 503 sin base. La regresión de almacenamiento mantuvo el 200 con base válida.

Windows denegó una escritura de control mediante una regla temporal de acceso al directorio. Al retirar la regla, el proveedor volvió a descifrar después de verificar el almacén. También se probó una apertura exclusiva real. Los demás escenarios indujeron pérdidas o cambios en archivos desechables y simularon el vencimiento mediante un reloj manual. No se ensayó una caída del sistema ni se validó Linux.

Quedan pendientes la formulación documental original de SEG-05 y SEG-08, SEG-17, SEG-18 y la CI remota. SEG-16 conserva su alcance de 16 fallos controlados. Sin pruebas web, integración de sesiones ni inicio de C3.

## T07-C3 · Rotación, recuperación y cierre técnico local de T07-C

El 17 de diciembre de 2026 se completó la validación local de [ARQ-04](ARQUITECTURA.md#arq-04--claves-de-aspnet-core-data-protection) en Windows. La aplicación exige una raíz adicional `DataProtection__TrustPath` para la referencia de integridad y el segundo indicador de bloqueo. La instalación debe preparar ese directorio fuera del anillo. El arranque no importa automáticamente anillos anteriores ni crea una referencia a partir de los archivos que recibe.

### Evidencia y límites

- [Rotación y recuperación](../Backend.Tests/Authentication/DataProtectionRecovery.cs). Se forzó una nueva clave mediante el gestor nativo sin esperar 90 días. Los datos anteriores siguieron siendo legibles hasta la revocación. Se renovó un certificado RSA sintético, se descifraron ambas generaciones con sus protectores y se comprobó el rechazo con el certificado incorrecto.
- La primera prueba de revocación encontró un descifrado con la caché anterior. El proveedor ahora comprueba el identificador de la clave contra las claves permitidas por la última inspección válida. Se repitió el rechazo con el protector activo y después de restaurar la copia.
- Se restauraron el registro y los XML protegidos desde otra carpeta, sin incluir protectores ni inventario en la copia. Se rechazaron una clave ausente, XML y registro modificados, una revocación omitida, una copia anterior a la revocación y una referencia ausente. El ejercicio usó archivos sintéticos en el mismo equipo. No ensayó la transferencia ni el cifrado del paquete operativo completo.
- [Monitor](../Backend.Tests/Authentication/DataProtectionTiming.cs). Se verificaron la programación inicial y el periodo de cinco segundos. Con reloj controlado, el último instante anterior a diez segundos conservó acceso y el límite exacto lo denegó. Se simularon inspecciones de 9 999, 10 000 y 15 000 ms. El plazo cuenta desde el inicio. Un error de lectura por apertura exclusiva denegó el acceso de inmediato y solo una comprobación satisfactoria lo restableció. El temporizador real también se ejercitó con la API activa.

### Riesgos de prioridad alta

| Control | Evidencia local en [pruebas de reinicio](../Backend.Tests/Authentication/DataProtectionRestart.cs) | Aceptación pendiente en S11 |
|---|---|---|
| SEG-25 | Mitigación parcial. Una regla NTFS denegó crear `protection.blocked`. Se confirmó la denegación del sistema operativo. Tras detectar la alteración, el proceso guardó el segundo bloqueo. Se retiró la regla, se restauró el XML original y otro proceso continuó bloqueado. | Denegar ambas escrituras y detener el proceso durante el incidente. Demostrar que un control externo conserva el cierre tras reiniciar, alerta al operador y exige revisión autorizada para reabrir. Sin esa garantía, impedir el reinicio desatendido ante la alerta de pérdida de persistencia. |
| SEG-26 | Mitigación parcial. Con el primer proceso detenido se sustituyeron todas las claves y el registro por otra instalación válida y se añadió un inventario falso en el almacén. El siguiente proceso rechazó el conjunto y conservó la referencia externa original. | Demostrar que el responsable del volumen de claves no puede sustituir la referencia, cambiar su ruta ni restaurar versiones antiguas. Ensayar manipulación conjunta, pérdida de la autoridad y recuperación desde custodia independiente. La separación local de carpetas no demuestra independencia de permisos, volumen o identidad de servicio. |

### Regresión final

| Comprobación local | Resultado |
|---|---|
| Backend Release con advertencias como errores y formato de ambos proyectos | 0 errores, 0 advertencias, formato correcto |
| xUnit | 196/196 sin omisiones, 179 anteriores y 17 de C3 |
| Repetición de Data Protection | 45/45, incluidas en las 196 |
| Test-ApiHealth y contratos HTTP | 200 en 5087 y regresiones de disponibilidad correctas |
| ESLint, TypeScript y compilación Vite | Correctos |
| Vitest | 41/41 |
| Playwright Chromium en 320, 390, 768 y 1440 px | 120/120 |
| Total sin duplicar la repetición | 357/357 |

Las pruebas utilizaron copias temporales y dependencias existentes. T07-D y T07-E deberán probar la continuidad de cookies y sesiones reales, los permisos actuales y la invalidación exigida por ARQ-02. No se iniciaron esas tareas. Linux, custodia, recuperación operativa, tiempos reales y despliegue siguen pendientes. SEG-16 permanece limitado a 16 fallos controlados. SEG-17, SEG-18, la redacción documental original de SEG-05 y SEG-08 y la CI remota continúan pendientes.

## T07-D1 · Infraestructura de autenticación y antifalsificación

Se registraron SignInManager, el esquema de cookies de Identity y la validación explícita de IAntiforgery. El [contrato privado](API-CONTRACTS.md#sesión-privada-y-permisos) distingue una sesión inválida de la indisponibilidad criptográfica mediante `503 authentication_unavailable`. Los errores usan ProblemDetails y las respuestas privadas llevan no-store. La aplicación conserva las dos rutas de salud. Las rutas auxiliares y la identidad sintética existen solo en el [servidor de pruebas](../Backend.Tests/Authentication/EditorialPipeline.cs).

| Riesgo | Prioridad | Evidencia local y alcance pendiente |
|---|---|---|
| SEG-27 | Alta | Debilitar cookies para desarrollo HTTP. Las pruebas en Development verificaron el rechazo de HTTP antes de leer la cookie y la ausencia de Set-Cookie. Con el esquema HTTPS simulado se comprobaron los prefijos, Secure, HttpOnly, SameSite=Strict, Path=/ y la ausencia de Domain, Expires y Max-Age. D2 amplía la evidencia con [HTTPS real en Windows](ARQUITECTURA.md#t07-d2--https-local-y-flujo-de-autenticación) y Firefox. |
| SEG-28 | Alta | Autenticar antes de comprobar el anillo. Un contador en el lector de cookies demostró que una identidad previamente válida no llega al lector tras perder el registro. Con el anillo bloqueado tanto la lectura privada como la escritura sin CSRF devolvieron 503. La vida pública mantuvo el 200. Repetir sobre las rutas definitivas en D2. |

Los [casos de infraestructura](../Backend.Tests/Authentication/EditorialPipelineTests.cs) verificaron la duración predeterminada de ocho horas y una configuración de dos horas con reloj controlado. Se rechazó el ticket en el instante de vencimiento y se comprobó que la actividad no lo renueva. Se probaron cabeceras ausentes, alteradas, duplicadas, tokens de formulario, ausencia de cookie, cambio de identidad y un token nuevo válido. Los errores 400, 401, 403 y 503 no incluyeron Location ni respuestas HTML.

Validación local en Windows con copia temporal. Release sin advertencias ni errores, formato de ambos proyectos correcto, xUnit 214/214 sin omisiones (196 anteriores y 18 de D1) y Test-ApiHealth en 5087 correcto. Las pruebas simularon el esquema HTTPS dentro del servidor de prueba. No se generaron certificados TLS ni se cambió la confianza del equipo. Sin regresión del frontend ni CI remota.

D2 permanece sin iniciar. Siguen pendientes la integración de los cuatro contratos, la renovación de tokens en el flujo real y la continuidad de sesiones. SEG-03, SEG-04, SEG-12 y SEG-13 conservan las verificaciones de integración y decisiones pendientes. El cierre global no está aprobado. SEG-25 y SEG-26 mantienen sus límites de S11.

## T07-D2 · Integración HTTP y validación TLS local

Los [cuatro endpoints](../Backend/Features/Authentication/AuthenticationEndpoints.cs) emiten y leen tickets de Identity, validan credenciales y eliminan las cookies al cerrar sesión. Las pruebas usaron cuentas sintéticas en SQLite temporal. El servidor exige una nueva obtención del token antifalsificación tras cada cambio de identidad. Se conserva la protección privada de D1, con ProblemDetails, no-store y ausencia de redirecciones.

| Riesgo | Evidencia del 17 de diciembre de 2026 |
|---|---|
| SEG-29 · Alta | La simulación de HTTPS puede ocultar errores del navegador. Firefox 146 en Windows rechazó la autoridad temporal en el perfil de control. Un segundo perfil aislado confió exclusivamente para esta prueba en esa autoridad adicional. Ambos mantuvieron acceptInsecureCerts=false. El flujo real en https://127.0.0.1:5443/ pasó con TLS validado también entre Vite y Kestrel. No se alteró la confianza de Windows. |
| SEG-04 | Firefox rechazó login sin token y logout sin token o con el anterior al login. Tras logout rechazó el token de la identidad previa. Un token nuevo permitió cerrar sesión. Ambas cookies conservaron Secure, HttpOnly, SameSite=Strict, Path=/ y duración de sesión. Se comprobó que no eran legibles desde document.cookie. |
| SEG-12 · Pendiente de T07-E | Tras login se conservó una copia aislada de la cookie. Otro proceso de Kestrel con el mismo anillo aceptó la sesión. Logout devolvió 204 y el navegador original recibió 401 al consultar session. La copia siguió obteniendo 200 hasta el vencimiento. La prueba registra esta limitación y deberá cambiar al incorporar la revocación. |
| SEG-03 y SEG-13 | Las capacidades proceden del ticket. Siguen pendientes la comprobación por petición y la decisión comercial sobre el alcance del cierre. No se revocaron sesiones global ni individualmente. |

Los [casos xUnit sobre TLS](../Backend.Tests/Authentication/AuthenticationEndpointTests.cs) verificaron además el rechazo de credenciales incorrectas, cuentas ausentes, inactivas y bloqueadas, cookies manipuladas, vencidas o protegidas con claves revocadas. Las cuatro rutas devolvieron 503 al perder el registro criptográfico. Health y ready mantuvieron 200 con la base temporal válida. El proxy HTTPS expuso health y excluyó ready. El ensayo adicional con Firefox y el reinicio entre procesos se ejecutaron fuera del recuento automatizado.

Regresión local en copias temporales. Release con advertencias como errores, formato de ambos proyectos, Test-ApiHealth, ESLint, TypeScript y build de Vite correctos. xUnit 220/220 (214 anteriores y seis de D2), Vitest 41/41 y Playwright Chromium 120/120 en cuatro anchos. Total 381/381. Se retiraron los perfiles temporales, la autoridad, las claves TLS y los datos sintéticos del ensayo del navegador.

Sin cuentas reales ni habilitación operativa. T07-E no se inició. Rate limiting y uniformidad temporal siguen pendientes de T07-F. Continúan los límites de SEG-16, los pendientes SEG-17 y SEG-18, la validación de SEG-25 y SEG-26 en S11, Linux y la CI remota.

## T07-E1 · Autorización vigente y cambios de seguridad

Regresión local en copias temporales de Windows. Pasaron 398/398 pruebas, con 237 xUnit (220 anteriores y 17 nuevas), 41 Vitest y 120 Playwright en Chromium. Release con advertencias como errores, formato de ambos proyectos, Test-ApiHealth, ESLint, TypeScript y Vite correctos. En la preparación se corrigieron una doble instancia de usuario en el contexto de prueba y dos aserciones señaladas por xUnit2010. Linux y CI remota pendientes.

SEG-03. Al emitir un ticket y en cada petición privada que presenta uno válido, EditorialSessionValidator contrasta cuenta activa, SecurityStamp y permisos con una lectura de SQLite. Las ocho combinaciones de edit, publish y availability se evaluaron con políticas independientes en rutas exclusivas de prueba. Un ticket obsoleto recibe 401 y se retira la cookie de autenticación. La falta de un permiso con sesión vigente devuelve 403. Un bloqueo exclusivo del archivo SQLite temporal en Windows produjo 503 sin Set-Cookie. Al liberar el archivo se aceptó la misma cookie. La ruta pública de salud siguió disponible.

| Riesgo | Prioridad | Evidencia y límite |
|---|---|---|
| SEG-30 · Escritura tras revocación concurrente | Crítica | En SQLite temporal se verificó el permiso de nuevo dentro de la transacción de escritura. Si la revocación confirmó primero, se insertaron cero filas. Si la escritura obtuvo primero el bloqueo, confirmó una fila antes de la revocación y el ticket quedó invalidado después. S8 debe integrar y repetir ambos casos con escrituras comerciales. |
| SEG-31 · Cambio de seguridad sin rotación atómica del sello | Alta | EditorialSecurityChanges agrupa estado, concesión o retirada de permisos o cambio de contraseña con la rotación del sello para cada operación. Un disparador sintético abortó la actualización del sello en los cuatro casos y se conservó el estado anterior. Las futuras herramientas de gestión deberán usar este servicio. |
| SEG-32 · Renovación indirecta de la sesión | Alta | Sin reemisión al validar. Con reloj controlado, la cookie se recuperó a las siete horas y fue rechazada al cumplir ocho horas desde la emisión. |
| SEG-33 · Confirmación del logout sin persistir la revocación | Alta | Pendiente de AUT-06 y E2. Probar el fallo de persistencia antes de confirmar la revocación según el alcance elegido. Se mantiene el comportamiento de D2, incluida la reutilización de una copia (SEG-12). |
| SEG-34 · Restauración de sesiones revocadas desde una base histórica | Alta | Pendiente de recuperación operativa en S11. Mantener cerrado el acceso privado, reconciliar estado, credenciales y permisos con una referencia vigente, invalidar sellos restaurados y demostrar el rechazo de tickets previos antes de reabrir. |

[CurrentAuthorizationTests](../Backend.Tests/Authentication/CurrentAuthorizationTests.cs) usa dos clientes HTTPS con cookies separadas y cuentas sintéticas. [SecurityTransactionTests](../Backend.Tests/Authentication/SecurityTransactionTests.cs) comprueba atomicidad y orden de las escrituras. Los clientes no representan pruebas físicas de dos dispositivos. SEG-13 sigue abierto. AUT-06 conserva pendiente la decisión comercial entre cierre individual y global. Sin cambios de logout, migraciones ni operaciones comerciales.

## T07-E2.1 · Persistencia y ciclo de vida de sesiones

AUT-06 aprobada para cierre individual. [Modelo y recuperación](MODELO-DATOS.md#sesiones-administrativas-t07-e21). Se registró el servicio de limpieza en Program.cs. E2.2 queda pendiente. La prueba de D2 que demuestra SEG-12 sigue vigente y la aplicación todavía no emite ni revoca registros de sesión.

### Inspección y pruebas físicas

Se descartó una generación preliminar con la herramienta global 10.0.8. Se regeneró en copia temporal con el manifiesto del proyecto y dotnet-ef 10.0.16. Antes de aplicar se inspeccionaron ambos scripts entre AddAdministrativeIdentity y 20261219003742_AddAdministrativeSessions. Up crea la tabla, tres CHECK, PK, FK, dos índices e inserta la fila de historial. Down elimina la tabla y la fila de historial. Ambos son transaccionales y no reconstruyen otras tablas.

- [Migración](../Backend.Tests/Data/AdministrativeSessionMigrationTests.cs). Instalación limpia y actualización con catálogo, fotos y cuentas sintéticas. Tras reabrir, revertir y reaplicar se verificaron datos previos, historial, integridad, FK, índices y las definiciones de los 20 triggers. La tabla reaparece vacía. Se comprobaron PK, formato, tipos, límites temporales, pertenencia y cascada.
- [Readiness](../Backend.Tests/Data/StorageReadinessTests.cs). El sondeo existente detecta historial anterior, tabla ausente y columna faltante con 503 y vuelve a 200 con esquema completo. Health sigue en 200. Los índices y restricciones se inspeccionan en las pruebas físicas, no en el sondeo.
- [Limpieza](../Backend.Tests/Data/AdministrativeSessionCleanupTests.cs). Se probaron 1.001 vencidas con dos filas aún no vencidas, una ya revocada. La primera pasada eliminó 1.000 y la segunda una. Un trigger sintético abortó el segundo lote y preservó el primero. Un escritor SQLite real retuvo la transacción mientras se consultaron health y ready por HTTP. La limpieza abandonó sin eliminar filas y pudo reanudarse tras liberar el bloqueo.

### Seguimiento de riesgos

| Riesgo | Prioridad | Control y pendiente |
|---|---|---|
| SEG-35 · Sesión de otra cuenta | Crítica | FK y cascada verificadas. E2.2 deberá comprobar el titular del ticket y de la fila. |
| SEG-36 · Emisión antes del commit o fila huérfana | Alta | Limpieza por vencimiento disponible. Probar el orden de emisión y fallos de persistencia en E2.2. |
| SEG-37 · Vencimientos divergentes | Alta | Restricciones de tiempo en SQLite. Unificar el instante del ticket y del registro en E2.2. |
| SEG-38 · Acumulación de sesiones | Media | Limpieza diaria acotada. Vigilar acumulación si los vencimientos superan la capacidad o se aplazan pasadas. |
| SEG-39 · Antiforgery entre sesiones del mismo usuario | Alta | Pendiente de vinculación y pruebas cruzadas en E2.2. |
| SEG-40 · Contención por limpieza | Alta | Transacción por lote, espera SQLite de un segundo y presupuesto entre lotes. Validar con carga operativa en S11. |
| SEG-41 · Pérdida de revocaciones en Down | Alta | Reversión destructiva comprobada. Mantener cerrado el editor hasta invalidar sesiones y sellos y verificar el rechazo de tickets históricos. Ensayo pendiente de S11 junto a SEG-34. |

SEG-12, SEG-13 y SEG-33 requieren integración en E2.2. SEG-30 continúa hasta probar las escrituras comerciales de S8. No se usaron cuentas, claves ni bases comerciales.

### Validación local de E2.1

Windows, copias temporales y datos sintéticos. Release con advertencias como errores, formato de ambos proyectos, Test-ApiHealth, ESLint, TypeScript y Vite correctos. Pasaron 407/407 pruebas, con 246 xUnit (237 previas y nueve nuevas), 41 Vitest y 120 Playwright Chromium. Un reloj controlado verificó que a los cinco segundos no se inicia otro lote. El límite no interrumpe una sentencia en curso. No se esperaron 24 horas reales ni se midió capacidad de producción. Linux, CI remota y recuperación operativa pendientes.

## T07-E2.2 · Cierre individual y consolidación de T07-E

Regresión local en Windows con copias temporales. Pasaron 422/422 pruebas, con 261 xUnit (246 anteriores y 15 nuevas), 41 Vitest y 120 Playwright Chromium. Release con advertencias como errores, Test-ApiHealth, ESLint, TypeScript y Vite correctos. La primera verificación de formato señaló tres inicializadores de prueba. Se corrigieron y se repitieron compilación, xUnit, salud y formato de ambos proyectos con resultado satisfactorio. Linux, CI remota y recuperación operativa pendientes. T07-F sin iniciar.

AUT-06 implementada en el backend. [Flujo de sesión](ARQUITECTURA.md#aut-06--cierre-individual-aprobado) y [contratos HTTP](API-CONTRACTS.md). La primera solicitud privada con un ticket anterior sin bwl:session exige autenticarse de nuevo. No se generaron migraciones. Se mantiene el esquema de E2.1.

### Evidencia y seguimiento

| Riesgos | Resultado local y límites |
|---|---|
| SEG-03 y SEG-31 | Siguen pasando los casos E1 de estado, contraseña, concesión y retirada de permisos, sello y rollback. La comprobación de sesión se integra en la misma consulta. Las modificaciones de cuenta deben seguir usando EditorialSecurityChanges. |
| SEG-12 y SEG-13 | En D2 se invirtió la expectativa del replay a 401 y se volvió a enviar la copia al vencer. Dos sesiones del mismo usuario y una de otra cuenta se aislaron por HTTPS. El cierre invalidó solo la fila seleccionada, incluso al reiniciar el host. Un cambio posterior de permiso invalidó la sesión restante del titular y conservó la otra cuenta. Pendiente el recorrido en dispositivos físicos. |
| SEG-30 | [Prueba de escritura sintética](../Backend.Tests/Authentication/SecurityTransactionTests.cs) en ambos órdenes tanto con logout como con cambio de permiso. Cero escrituras si la revocación confirma primero. Una si la escritura obtiene antes la transacción y revalida. Repetir en S8 con cada escritura comercial. |
| SEG-32 y SEG-37 | Se compararon instantes de emisión y vencimiento del ticket con la fila usando reloj fraccionario. Duración de 28.800 segundos por defecto, sin renovación. Se rechazaron una fila futura y un vencimiento divergente. |
| SEG-33 y SEG-36 | Una FK diferida sintética provocó fallos reales de commit en SQLite durante alta y cierre. Respuestas 503 sin Set-Cookie, rollback y reintento correcto. Health y ready continuaron en 200. Dos cierres concurrentes dieron 204 y 401. Un interceptor simuló un fallo posterior al commit. El alta dejó una fila sin cookie que vencerá y el cierre conservó la revocación. |
| SEG-34 y SEG-41 | Se restauró una copia SQLite anterior al logout con el servidor detenido y se comprobó que la fila restaurada carecía de revocación. Se eliminaron sesiones y renovaron sellos en una transacción antes de reabrir. Con el mismo anillo se rechazó la copia y se permitió un login nuevo. Es una prueba del procedimiento manual en datos sintéticos. La restauración por sí sola puede reactivar sesiones. Mantener el bloqueo operativo y el ensayo de reversión, conciliación y restauración en S11. |
| SEG-35 y SEG-39 | Se rechazaron tickets sin identificador, con identificador duplicado, sin fila o con otro titular. Una sesión recibió el token y la cookie antiforgery de otra del mismo usuario. El cierre devolvió 400 y ninguna fila fue revocada. |
| SEG-38 y SEG-40 | Continúan pasando los límites de limpieza, conservación de filas vigentes y contención de E2.1. Quedan pendientes la carga real y la observación de acumulación en S11. |

Las pruebas de [aislamiento](../Backend.Tests/Authentication/IndividualSessionTests.cs) y [persistencia](../Backend.Tests/Authentication/SessionPersistenceTests.cs) usan Kestrel, certificado temporal con confianza limitada al cliente de prueba y SQLite temporal. El reinicio se ensayó reconstruyendo el host. No se simuló un corte eléctrico. Playwright cubre la regresión pública. La integración del editor con navegador y teléfono sigue pendiente de S9 y S12.

## T07-F1 · Política de contraseñas, bloqueo y uniformidad

[Política y transacciones](ARQUITECTURA.md#t07-f1--contraseñas-e-intentos-fallidos). Se reutilizan AccessFailedCount, LockoutEnd, LockoutEnabled y ConcurrencyStamp. Sin migraciones ni dependencias nuevas. Las credenciales completas rechazadas reciben 401 unauthenticated. La falta de almacenamiento devuelve 503. El bloqueo no cambia el sello ni interrumpe sesiones ya válidas.

### Validación local en Windows

Copias temporales, SQLite físico, datos y certificados sintéticos. 434/434 pruebas aprobadas, con 273 xUnit (261 anteriores y doce nuevas), 41 Vitest y 120 Playwright Chromium. Compilación Release con advertencias como errores, formato de ambos proyectos, Test-ApiHealth, ESLint, TypeScript y Vite correctos.

- [Política](../Backend.Tests/Authentication/EditorialIdentityTests.cs). Alta con 14, 15, 128 y 129 puntos de código, caracteres fuera del plano básico y espacios finales. Cambio de contraseña sin requisitos de composición. Se verificó que ni el recorte ni la ampliación producen una coincidencia.
- [Bloqueo](../Backend.Tests/Authentication/LockoutTests.cs). Cuatro solicitudes simultáneas dejaron cuatro fallos. Otras tres concurrentes iniciaron un solo bloqueo, sin prolongación y con contador a cero. Se contrastó LockoutEnd con el reloj UTC más 15 minutos. El vencimiento se representó con una fecha pasada en la base temporal. No se esperaron 15 minutos reales. Una contraseña correcta ya verificada no obtuvo sesión cuando otro escritor confirmó antes el quinto fallo. Disparadores sintéticos abortaron el bloqueo y el alta de sesión tras reiniciar el contador. Ambos casos conservaron cuatro fallos, sin cookies, con 503 y salud pública en 200. El reintento explícito posterior funcionó.
- [Reinicio y registros](../Backend.Tests/Authentication/LockoutRestartTests.cs). Tres procesos independientes de la API compartieron el almacenamiento temporal. El primero dejó cuatro fallos, el segundo aplicó el bloqueo al quinto y el tercero rechazó la contraseña correcta sin prolongarlo. Se inspeccionaron stdout y stderr en busca de valores sintéticos de usuario, contraseña, hash, sello, cookies y tokens sin coincidencias. La primera preparación falló al reexportar un certificado no exportable en Windows. Se corrigió guardando el PFX temporal al crearlo. Se mantuvo la validación TLS sin cambiar la confianza del sistema.

### SEG-15 · Medición de rechazo por HTTPS

[Ensayo local](../Backend.Tests/Authentication/CredentialUniformityTests.cs) con orden rotatorio, una ronda de calentamiento y 20 observaciones por caso. Se reinició el contador de la cuenta activa cada cuatro rondas solo en la base de prueba para medir siempre la contraseña incorrecta sin llegar al bloqueo. Coincidieron estado, cuerpo y cabeceras salvo la fecha HTTP, excluida de la comparación. Sin Set-Cookie ni Retry-After.

| Caso | p50 (ms) | p95 (ms) |
|---|---:|---:|
| Inexistente | 207,69 | 212,51 |
| Inactiva | 206,06 | 216,31 |
| Bloqueada | 204,18 | 213,71 |
| Contraseña incorrecta | 206,48 | 214,31 |

La espera mínima elegida de 200 ms amortigua diferencias en condiciones locales. No garantiza tiempos constantes ni cubre saturación o contención prolongada. Repetir con carga representativa y el alojamiento definitivo. Linux y CI remota pendientes.

### Seguimiento de riesgos

| Riesgo | Prioridad | Estado |
|---|---|---|
| SEG-07 · Abuso de autenticación | Alta | Abierto. Bloqueo por cuenta verificado. Falta limitar solicitudes en F2. |
| SEG-15 · Enumeración | Alta | Mitigación HTTP y temporal verificada localmente. Mantener seguimiento abierto hasta comprobar el entorno operativo y registros externos. |
| SEG-42 · Pérdida de incrementos concurrentes | Alta | Mitigado localmente mediante relectura bajo transacción de escritura y rollback. No repetir commits de resultado incierto. |
| SEG-43 · Suplantación de IP | Alta | Pendiente de F2 y comprobación del proxy real en S11. |
| SEG-44 · Agotamiento de CPU o memoria | Alta | La verificación sintética consume recursos también para usuarios inexistentes. F2 deberá acotar la carga. |
| SEG-45 · Bloqueos reiterados deliberados | Alta | Un intento durante el bloqueo no lo extiende. Un nuevo ciclo después del vencimiento sigue siendo posible. Pendientes F2 y recuperación operativa ARQ-05. |
| SEG-46 · Reinicio o multiplicación de cuotas por proceso | Media | Pendiente de F2. El contador por cuenta de Identity sí persiste. |

F2 y T07-G sin iniciar.

## T07-F2 · Limitación del login y cierre técnico de T07-F

Regresión final en Windows con datos sintéticos y copias temporales. 441/441 pruebas aprobadas, con 280 xUnit (273 anteriores y siete casos adicionales), 41 Vitest y 120 Playwright Chromium. Release con advertencias como errores, formato de ambos proyectos, ESLint, TypeScript, Vite y Test-ApiHealth correctos. CI remota, Linux y validación operativa pendientes. T07-G sin iniciar.

Solo POST /api/auth/login. [Arquitectura y límites](ARQUITECTURA.md#t07-f2--control-de-solicitudes-de-login), [contrato](API-CONTRACTS.md) y [respuesta 429](API-DTO.md#errores-comprobables). Sin cambios de esquema, configuración de producción ni dependencias.

### Pruebas locales y alcance

- [Cuotas y confianza](../Backend.Tests/Authentication/LoginWindowTests.cs). La décima petición obtuvo sesión y la undécima devolvió 429 antes del CSRF. Con reloj monotónico controlado, Retry-After fue 60 al agotar cuota, 48 a los 12,501 s y 1 a los 59,999 s. A los 60 s se admitieron diez nuevas solicitudes. Se verificaron ventanas independientes, IPv4 mapeada, variantes de IPv6, encabezados falsos y un salto de proxy explícito sobre loopback. El anillo indisponible y HTTP sin TLS mantuvieron prioridad. No se esperó un minuto real.
- [Concurrencia](../Backend.Tests/Authentication/LoginConcurrencyTests.cs). Con dos consultas de autenticación retenidas mediante interceptor, doce solicitudes de orígenes simulados recibieron 429 con Retry-After de un segundo y cero en cola. Solo se observaron las dos consultas iniciales. Health, ready, session y logout continuaron disponibles. Tras cancelar un cliente HTTPS y provocar una excepción de lectura en el otro, se recuperaron los dos permisos y un nuevo acceso tuvo éxito.
- [Reinicio](../Backend.Tests/Authentication/LockoutRestartTests.cs). Tres procesos con SQLite temporal. Tras consumir la cuota y recibir 429, la siguiente instancia admitió la solicitud que completó el quinto fallo persistido. El tercer proceso respetó el bloqueo sin prolongarlo. Sin coincidencias de los valores sintéticos buscados en salida estándar y errores, incluida la cabecera IP falsificada. El examen no cubre registros de infraestructura externa.
- Capacidad de particiones. Se ocuparon 4.096 entradas. La siguiente dirección fue rechazada sin expulsar cuotas activas y se admitió al vencer la ventana. Medición local de 2.155.672 bytes asignados en el hilo del ensayo, incluidas direcciones y aserciones. No mide memoria retenida ni garantiza un límite de bytes del proceso.

### Uniformidad y espera de F1

[Medición HTTPS](../Backend.Tests/Authentication/CredentialUniformityTests.cs) aislada en Windows. Veinte muestras por caso y modalidad después del calentamiento, con orden rotatorio y cuota independiente por ronda. Estado, cuerpo y cabeceras equivalentes salvo Date. Valores p50 / p95 en milisegundos.

| Caso | Secuencial | Pares concurrentes |
|---|---|---|
| Inexistente | 205,76 / 211,60 | 207,15 / 216,44 |
| Inactiva | 205,51 / 208,81 | 207,19 / 226,12 |
| Bloqueada | 203,52 / 208,62 | 206,25 / 231,86 |
| Contraseña incorrecta | 204,58 / 211,60 | 210,69 / 244,95 |

Con dos solicitudes, la distancia máxima entre medianas fue 4,44 ms. El p95 más alto correspondió a la ruta con escritura de fallo. Se conserva la espera asíncrona de F1 fuera del permiso de verificación. Las respuestas pendientes aún consumen recursos. Estas muestras no demuestran tiempo constante ni capacidad sostenida bajo ataque.

### Seguimiento de riesgos

| Riesgo | Evidencia y pendientes |
|---|---|
| SEG-07 | Bloqueo y cuotas verificados en local. Pendientes carga real, NAT compartida y transporte en S11. |
| SEG-15 | Uniformidad HTTP comprobada con uno y dos intentos simultáneos. Repetir tiempos y revisión de logs con proxy real en S11. |
| SEG-42 | Los cuatro fallos concurrentes admitidos siguen contabilizados. Las pruebas reintentan únicamente tras 429 explícito por concurrencia. |
| SEG-43 | Confianza restringida a IP configurada y último salto. Verificar red real, saneamiento y exclusión de acceso directo en S11. |
| SEG-44 | Dos verificaciones, sin cola y particiones acotadas. Sigue siendo posible saturar los accesos con fuentes distribuidas o cuerpos lentos. Medir y ajustar en S11. |
| SEG-45 | Abierto. Un tercero puede provocar otro bloqueo después del vencimiento. Mantener recuperación ARQ-05 y vigilancia operativa. |
| SEG-46 | Reinicio de cuota confirmado. Varias instancias multiplicarían la capacidad. Revisar topología en S11 antes de escalar. |

Incidencias del ensayo. Un reloj de prueba compartido con Data Protection causó tres 503 al simular el avance de ventana. Se aisló el reloj de cuotas. Se corrigieron comprobaciones de nulabilidad en las estadísticas de prueba y formato de bucles en el ensayo temporal.

### T07-G1 · Primera cuenta administrativa

Implementación local pendiente de aprobación técnica. [Procedimiento y límites de confianza](ARQUITECTURA.md#alta-inicial-por-consola-privada--t07-g1). Sin rutas nuevas, migraciones, cambios de dependencias ni alta desde HTTP.

`Program.cs` desvía el comando a `Features/Authentication/AdministratorProvisioning.cs`. Se exige el argumento único, terminal interactiva, configuración explícita de la base existente y protección disponible. La consola desactiva proveedores de registro, oculta las pulsaciones, limpia el búfer de entrada y evita mostrar excepciones. Identity necesita cadenas administradas cuya eliminación inmediata de memoria no se garantiza.

`Data/ProvisioningDatabase.cs` reutiliza la comprobación de esquema de `Data/StorageReadiness.cs`. Antes de pedir credenciales consulta en modo lectura el historial, tablas y columnas, índices previstos, relaciones, 20 triggers, WAL, integridad física y referencial y ausencia de migración en curso, usuarios y revisiones. Cualquier autoría histórica exige conciliación externa (SEG-17/18). Estas verificaciones no autentican el origen de la copia ni certifican equivalencia de todo el DDL.

Un mutex por ruta excluye ejecuciones en la misma sesión de Windows. La barrera final frente a sesiones distintas o rutas alternativas es repetir las comprobaciones dentro de la transacción de escritura de SQLite. No se mantiene esa transacción durante la interacción humana. Identity aplica F1 y guarda el usuario activo con bloqueo habilitado y las tres declaraciones de permiso en la misma transacción. Se vuelve a comprobar el anillo tras la entrada y antes del commit. Los bloqueos e inventarios de T07-C son independientes de la transacción SQLite.

#### Evidencia de G1

24 casos nuevos en `Backend.Tests/Authentication/AdministratorProvisioningTests.cs` y `ProvisioningRejectionTests.cs`. Windows, procesos locales, identidad sintética y almacenamiento temporal.

| Grupo | Casos | Resultado observado |
|---|---:|---|
| Alta, repetición, simultaneidad y rollback | 4 | Una cuenta con tres permisos. Fallos inyectados después de cada guardado dejaron ambas tablas vacías y permitieron reintentar. |
| Entrada simulada | 8 | Rechazo por entorno, titular, permisos, longitud, discrepancia, Esc y excepción. Sin eco de datos de prueba ni detalles internos. |
| Almacenamiento y anillo | 8 | Rechazo previo al diálogo por ausencia, corrupción, bloqueo exclusivo de archivo, tabla o índice ausente, historial incompatible, autor huérfano o pérdida del marcador. |
| Autoría y procesos con redirección | 3 | Conservación de referencias históricas. Salida 1 silenciosa con flujo redirigido, también con argumento adicional. |
| Continuidad HTTP | 1 | Kestrel sin alta al arrancar, health y ready correctos e inicio HTTPS de la cuenta sintética después del alta. |

Comprobación adicional en terminal interactiva Windows con Testing, DPAPI y SQLite temporal migrada. Un segundo proceso terminó con código 1 mientras el primero esperaba confirmación. Se completaron los seis campos sin eco, con salida 0. Una ejecución posterior terminó con código 1. No se comprobó una denegación por ACL ni aislamiento frente a un operador privilegiado.

Incidencia corregida durante el ensayo. Cuatro casos rechazaron inicialmente la base migrada. La reconstrucción histórica de T07-B declara `Revisions.DraftKey` virtual sin tipo explícito. Se verificó esa representación física sin modificar las migraciones.

Regresión local **465/465** (304 xUnit, 41 Vitest y 120 Playwright Chromium). Release sin errores ni advertencias, formato de ambos proyectos, ESLint, TypeScript, Vite y health HTTP 200 correctos. CI remota, Linux y operación real pendientes.

#### Riesgos de G1 a S11

| Riesgo | Prioridad | Seguimiento |
|---|---|---|
| SEG-47 · Alta duplicada o no autorizada | Crítica | Exclusión y atomicidad verificadas localmente. Pendientes custodia, autorización del operador y correspondencia entre entorno y base en S11. |
| SEG-48 · Reutilización o consumo simultáneo de códigos | Crítica | Abierto para G2. Probar consumo único y expiración incluso bajo concurrencia. |
| SEG-49 · Exposición de contraseña al operador | Crítica | Entrada sin eco verificada. Pendientes aislamiento del titular y pruebas de AUT-08 en G3/S11. |
| SEG-50 · Recuperación fraudulenta por verificación insuficiente | Alta | Abierto. Ensayar los dos canales y el rechazo por discrepancias conforme a ARQ-05. |
| SEG-51 · Reactivación de códigos al restaurar respaldos | Alta | Abierto para G2/S11. Invalidar códigos pendientes antes de reabrir el acceso, junto con la revisión de permisos y sesiones de SEG-10/34/41. |

El alta inicial no restablece accesos ni desbloquea cuentas. Siguen pendientes la recuperación asistida y los controles operativos de SEG-06/08/14/45. Sin acceso remoto ni ejecución de G2, G3 o T07-H.

### T07-G2 · Códigos de recuperación

G1 aprobada localmente con 465 pruebas. G2 reutiliza [Identity y la protección del anillo](ARQUITECTURA.md#alcance-interno-de-t07-g2) y [AspNetUserTokens](MODELO-DATOS.md#recuperación-administrativa-t07-g2). Sin cambios de contratos HTTP, esquema, dependencias, interfaz ni transporte. No existe todavía un canal de recuperación para usuarios reales.

Archivos de implementación en `Backend/Features/Authentication`. `EditorialIdentity.cs` registra el proveedor específico, `RecoveryTokenProvider.cs` genera el código y compara la huella, y `AdministrativeRecovery.cs` gestiona la transacción, el sello y las sesiones. El resultado de un reset rechazado es genérico. No se reintenta automáticamente una emisión o consumo cuyo resultado se desconoce.

#### Pruebas de G2

Regresión local **483/483** (322 xUnit, 41 Vitest y 120 Playwright Chromium). Release con advertencias como errores, ESLint, TypeScript, Vite y health HTTP 200 correctos. El formato detectó dos saltos de línea en un inicializador de prueba. Tras corregirlos se repitieron Release, formato de ambos proyectos y los 18 casos de G2 con éxito. CI remota, Linux, AUT-08 y recuperación operativa pendientes. G2 queda a la espera de aprobación técnica.

18 casos adicionales en `Backend.Tests/Authentication/AdministrativeRecoveryTests.cs` y `RecoveryTransactionTests.cs`. Datos sintéticos, SQLite temporal y procesos de Windows.

| Grupo | Casos | Criterio verificado |
|---|---:|---|
| Sesiones y cuentas | 3 | Rechazo de dos cookies y una copia, contraseña anterior y reutilización. F1, login ordinario, desbloqueo y conservación de permisos y activación. |
| Vigencia, separación e integridad | 5 | Reloj simulado a 899, 900 y −1 segundos. Sustitución, otra cuenta, revocación, cambio de sello, fila manipulada e intento directo fuera del flujo. |
| Concurrencia y reinicio | 4 | Dos conexiones independientes para emisión, consumo y fallos cuarto y quinto. Tras reiniciar el host sigue siendo posible acertar en el quinto intento. |
| Fallos de persistencia | 4 | Triggers temporales abortan escrituras sobre usuario, sesiones y token. Se conserva el estado previo y se verifica la recuperación posterior. |
| Diagnóstico y disponibilidad | 2 | Captura de registros con fallo SQLite inducido, sin secretos de prueba. Pérdida del marcador criptográfico y health público disponible. |

Ensayo adicional fuera del conteo. En una copia temporal, dos procesos de prueba independientes compartieron exclusivamente la base, el anillo y el inventario sintéticos. El primero emitió y confirmó cuatro errores. El segundo confirmó la eliminación de la fila en el quinto fallo. Se eliminó la copia del ensayo. Sin entrega a personas ni transporte remoto.

Incidencias del ensayo. La prueba de login volvió a pedir la emisión de la cookie antiforgery existente. Se reutilizó el token anónimo tras el rechazo, sin cambiar el servidor. El analizador xUnit2012 rechazó una aserción de colección. Se corrigió sin imprimir los valores inspeccionados.

#### Seguimiento de riesgos tras G2

| Riesgos | Estado y evidencia pendiente |
|---|---|
| SEG-06 y SEG-45 | Recuperación sintética de una cuenta bloqueada verificada. Continúan posibles el bloqueo reiterado y la pérdida de los canales de verificación. |
| SEG-08 y SEG-14 | Huella protegida y registros locales comprobados. Pendientes la custodia, la entrega privada y los registros del alojamiento. |
| SEG-47 y SEG-48 | Se conserva la exclusión de G1. Consumo único y límite de intentos comprobados localmente. Pendiente la autorización operativa del emisor. |
| SEG-49 y SEG-50 | Abiertos. G3/S11 deberán demostrar aislamiento del titular, dos vías independientes de verificación y rechazo ante discrepancias. |
| SEG-51 | Abierto. Ensayar en S11 una restauración anterior al consumo e impedir la reutilización de recuperaciones y sesiones antiguas antes de reabrir. |

### T07-G3 · Interacción privada y cierre local de T07-G

G1 y G2 aprobadas localmente. [Procedimiento de operador y titular](ARQUITECTURA.md#procedimiento-local-de-t07-g3). `Program.cs` selecciona un único comando antes del arranque web. `RecoveryConsole.cs` separa emisión y revocación del restablecimiento, con la entrada oculta de `AdministratorProvisioning.cs` y los controles de `ProvisioningDatabase.cs`. La recuperación admite cuentas e historial existentes. El alta inicial conserva sus dos vetos. Sin endpoints, migraciones, dependencias, transporte remoto ni alta de usuarios reales.

#### Evidencias de G3

**496/496 locales** con 335 xUnit, 41 Vitest y 120 Playwright Chromium. Se conservaron las 483 pruebas previas y se añadieron 13 casos. Release sin errores ni advertencias, formato de los dos proyectos, ESLint, TypeScript, Vite y health HTTP 200 correctos. Cierre local pendiente de aprobación técnica. CI remota, Linux y validación operativa en S11 pendientes. Sin iniciar T07-H.

| Ensayo | Casos nuevos | Evidencia local |
|---|---:|---|
| Interacción de operador y titular | 1 | Pulsaciones sintéticas, salida de entrega separada, registros sin secretos, uso único, rechazo de sesión y contraseña anteriores, login HTTPS y health. |
| Cancelación y datos no confirmados | 7 | Entorno, canales, usuario, Esc en los tres modos y contraseñas distintas. Conservación de la fila previa, hash, sello y sesión. Revocación explícita posterior. |
| Procesos con redirecciones | 4 | Salida 1 silenciosa para los tres comandos y un argumento con valor adjunto, sin creación de base. |
| Restauración aislada | 1 | Copia SQLite con una sesión, dos recuperaciones y un permiso retirado posteriormente. Reconciliación, eliminación y renovación de sellos en transacción sin servidor. Comprobación de identidades, cuenta inactiva, autor histórico y permisos efectivos. |

Los tres primeros grupos están en `InteractiveRecoveryTests.cs`. `RestoredRecoveryTests.cs` contiene solo el ensayo sintético de mantenimiento. Tras reemplazar el hash restaurado se rechazaron la cookie copiada y la contraseña antigua. Se comprobaron ambos códigos anteriores antes de reabrir, login nuevo, edición permitida y publicación denegada. No se expuso una función de invalidación masiva en la consola.

**Comprobación adicional de Windows fuera del conteo.** Terminal interactiva real con pulsaciones automatizadas, entorno Testing, DPAPI y SQLite temporal. Un argumento adicional fue rechazado. Se comprobó emisión, cancelación con Esc y consumo posterior del mismo código, sin eco de usuario, código ni contraseña durante la entrada. El operador ve el código emitido en su terminal privada. Una segunda recuperación se verificó con una copia de la base resultante en Kestrel HTTPS local, el mismo anillo y certificado sintético. Sesión inicial 401, login ordinario correcto, sesión 200 y health 200. Se eliminaron las copias del ensayo interactivo y su comprobación adicional.

#### Riesgos residuales y límites de cierre

| Riesgo | Resultado y pendiente |
|---|---|
| SEG-06, SEG-45 | Recuperación local verificada. Persisten la pérdida de ambos canales y los bloqueos deliberados. |
| SEG-08, SEG-14, SEG-49 | Entrada oculta y separación funcional locales. SEG-49 abierto. El operador conoce el código y un administrador privilegiado puede controlar la terminal. Pendientes aislamiento del shell, registros efectivos y AUT-08. |
| SEG-47, SEG-48 | Se conservan las garantías locales de alta inicial y consumo único. Pendientes permisos efectivos del operador y custodia del entorno. |
| SEG-50 | Abierto. La declaración de dos canales es un control de procedimiento. Falta verificar contactos independientes, identidad y escalamiento real. |
| SEG-10, SEG-17, SEG-18, SEG-34, SEG-41, SEG-51 | Ensayo local de conciliación, autoría e invalidación. SEG-51 abierto. S11 debe comprobar procedencia de respaldos, permisos, sellos, credenciales, claves y bloqueo de reapertura en el entorno definitivo. |

## T07-H · Consolidación técnica local

T07-A a T07-G aprobadas en local. Este apartado actualiza los estados históricos conservados en las secciones anteriores. T07-H queda a revisión del Tech Lead. Sin autorización de integración, publicación ni cierre definitivo del sprint.

### Validación integral

- Windows en copias temporales, dependencias ya disponibles, restauración .NET desde caché local. Release de API y pruebas sin errores ni advertencias, formato de ambos proyectos correcto. **496/496** con 335 xUnit sin omisiones, 41 Vitest y 120 Playwright Chromium. ESLint, TypeScript y Vite correctos. No se alteraron umbrales, filtros ni reintentos.
- EF 10.0.16 confirmó coincidencia entre modelo y snapshot con `migrations has-pending-model-changes`. El listado sin conexión identifica InitialCatalogPersistence, AddAdministrativeIdentity y AddAdministrativeSessions. El estado aplicado se comprobó en las bases temporales mediante [9 pruebas de migraciones](../Backend.Tests/Data/MigrationTests.cs) y 37 de Identity y sesiones. Instalación limpia, actualización, Down y reaplicación, integridad, FK, índices, restricciones y las 20 definiciones de triggers verificadas. Sin generar migraciones.
- [Sondas](../Backend.Tests/Data/StorageReadinessTests.cs) con 27 casos, incluido HTTP 503 de ready con esquema ausente, anterior o incompleto y 200 tras migrar. Health conserva HTTP 200 y el cuerpo esperado incluso ante fallos privados. El script independiente también confirmó health. El aviso de protección ausente al inspeccionar EF es el esperado para esta copia sin aprovisionar.
- Las pruebas de Identity verifican los tres permisos independientes. Protección persistente, vencimiento absoluto, antiforgery por sesión, cierre individual, invalidación global por sello, bloqueo de cuenta, cuotas por IP y consola privada mantienen su cobertura. No existe acción de cierre global iniciada por el usuario. La evidencia de navegador Firefox con TLS es la de D2. No se repitió en H. Playwright ejercita la web pública.
- Revisión del arranque y configuración. El servidor HTTP no invoca los comandos de alta, instalación de claves ni recuperación. No se encontraron usuarios sembrados, migraciones automáticas, certificados incluidos, excepciones HTTP privadas ni confianza automática en proxies. La instalación definitiva, los permisos, la terminación TLS y los secretos del alojamiento quedan fuera de esta revisión.
- Revisión de duplicaciones. G1 y G3 repiten parte de la inicialización de consola y de las comprobaciones de terminal. Comparten lectura oculta, configuración y validación física de la base. Las definiciones históricas de triggers y los SQL de B1/B2 se conservan para reproducibilidad. B1 sigue siendo evidencia de revisión y no debe ejecutarse. No se modificó el comportamiento de la aplicación.

### Registro consolidado de riesgos

Una clasificación principal por riesgo. La verificación local cubre el escenario y sistema ensayados. Los riesgos parciales y pendientes siguen abiertos para su alcance restante. Se conserva la reserva sobre la formulación documental original de SEG-05 y SEG-08.

| Estado principal | Cantidad | Alcance |
|---|---:|---|
| Mitigado y verificado localmente | 25 | Evidencia automatizada o ensayo local identificado |
| Parcialmente mitigado | 15 | Quedan escenarios sin demostrar |
| Abierto | 3 | Sin control suficiente para el caso residual |
| Pendiente de integración en S8 | 1 | Escritura comercial |
| Pendiente de validación operativa en S11 | 7 | Requiere entorno o procedimiento definitivo |

**Mitigados y verificados localmente**

- SEG-01 y SEG-02. Preservación de triggers, índices y restricciones. SEG-09 y SEG-11. Readiness del esquema y autoría referencial sintética.
- SEG-03 y SEG-04. Permisos vigentes y antiforgery. SEG-12 y SEG-13. Copias de cookies revocadas y continuidad de otras sesiones conforme a AUT-06.
- SEG-19, SEG-20 y SEG-21. Historial y esquema transaccionales, FK activas, limpieza y comprobación del catálogo.
- SEG-23 y SEG-24. Aprovisionamiento explícito del anillo y rechazo de alternativas inseguras. SEG-27, SEG-28 y SEG-29. Atributos seguros, disponibilidad previa y evidencia HTTPS de D2.
- SEG-31, SEG-32 y SEG-33. Cambio atómico del sello, duración absoluta y persistencia del logout. SEG-35, SEG-36, SEG-37 y SEG-39. Titular, commit previo a cookie, vencimiento común y antiforgery por sesión.
- SEG-42 y SEG-48. Persistencia de incrementos concurrentes y consumo único del código.

**Parcialmente mitigados**

- SEG-05 y SEG-08. Protección en reposo y control de exposición local. Pendientes Linux, custodia y registros reales. SEG-06 y SEG-14. Recuperación local sin acreditar el canal privado definitivo.
- SEG-07 y SEG-15. Cuotas, bloqueo y respuestas uniformes. Repetir carga y mediciones temporales en el alojamiento. Sin promesa de tiempo constante.
- SEG-16. Solo 16 fallos controlados con rollback. Sin evidencia ante terminación abrupta, caída de sistema o corte eléctrico. SEG-22. El ejecutor externo debe abortar y revertir ante el primer error.
- SEG-25 y SEG-26. Marcador externo e inventario comprobados localmente. Pendientes independencia real de custodia y pérdida simultánea de ubicaciones.
- SEG-38 y SEG-40. Limpieza acotada y contención controlada. Falta carga sostenida. SEG-44. Dos verificaciones simultáneas y particiones acotadas, con saturación distribuida todavía posible.
- SEG-47. Exclusión y alta transaccional verificadas. Autorización operativa del emisor pendiente. SEG-51. Invalidación sintética de códigos restaurados. Repetir con copias y procedimientos reales antes de reabrir.

**Abiertos**

- SEG-45. Un tercero puede iniciar otro ciclo de bloqueo. SEG-49. El operador conoce el código y no se ha demostrado aislamiento frente a privilegios del host. SEG-50. La declaración de dos canales no acredita identidad.

**Pendiente de integración en S8**

- SEG-30. Repetir la verificación de autorización dentro de cada escritura comercial y probar ambos órdenes de concurrencia. Solo se ensayaron operaciones sintéticas.

**Pendientes de validación operativa en S11**

- SEG-10, SEG-17 y SEG-18. Conciliar permisos vigentes y autores reales y ensayar recuperación completa tras Down destructivo de Identity.
- SEG-34 y SEG-41. Invalidar sesiones y sellos restaurados antes de reabrir, incluso tras perder la tabla de revocaciones.
- SEG-43 y SEG-46. Validar salto confiable, eliminación de cabeceras falsas y alcance por proceso de las cuotas en la topología definitiva.

Siguen pendientes AUT-08, aislamiento del titular, verificación efectiva de identidad, Linux y recuperación operativa. Los ensayos sintéticos de G3 no autorizan acceso remoto ni reapertura en producción.

### CI y preparación del PR

El [workflow](../.github/workflows/ci.yml) conserva frontend con Playwright y el backend Release con health en Ubuntu. Añade un trabajo en Windows por DPAPI, ACL y bloqueo exclusivo de archivos. El trabajo restaura Backend.Tests y compila la API referenciada y las pruebas en Release antes de ejecutar dotnet test. Cada comando se ejecuta en su propio paso, sin tolerancia a errores ni reintentos. Se comprobó la estructura YAML y se ejecutaron los controles locales. La ejecución remota y la exigencia del nuevo check en la protección de rama siguen pendientes. Un push por sí solo no dispara este workflow sin un evento de PR hacia main o de grupo de integración.

Base local `main` y ancestro común `9729738`. Hasta `57cc4d9` hay 20 commits de la rama, 111 archivos, 13 405 líneas añadidas y 54 eliminadas. El inventario del candidato incluye además los cambios locales y los archivos sin seguimiento. La comparación incluye el sprint completo, también ajustes de documentación de S6.

**Candidato local frente a main.** 123 archivos, 108 añadidos, 15 modificados y ninguno eliminado. 15 349 líneas añadidas y 56 eliminadas. Cómputo con git diff --numstat y líneas de los archivos nuevos sin seguimiento. El inventario incluye este documento.

- Inspección de rutas y patrones de secretos en el candidato y en las adiciones del historial de la rama. Se revisaron las coincidencias de credenciales sintéticas y el argumento inválido de prueba. Sin indicios de secretos reales, claves privadas, certificados, bases, temporales o binarios accidentales. Es una revisión heurística.
- `git diff --check main` señala cinco avisos en los cuatro SQL históricos. Hay una línea con espacios en B2 Down y cuatro finales con línea vacía. No se editaron los artefactos históricos. Sin avisos en el resto del diff rastreado.
- **Antes de abrir el PR**, el Tech Lead debe incorporar el trabajo local de G y H, incluidos 11 archivos sin seguimiento (seis de pruebas y cinco de backend), revisar la versión final y publicar la rama. Un PR del HEAD actual omitiría G y la actualización de CI. Sin cambios funcionales pendientes de autorización identificados en esta revisión. Ninguna comprobación local autoriza merge.

<details>
<summary>Añadidos (108)</summary>

```text
.config/dotnet-tools.json
.gitattributes
Backend.Tests/Authentication/AdministrativeRecoveryTests.cs
Backend.Tests/Authentication/AdministratorProvisioningTests.cs
Backend.Tests/Authentication/AuthenticationEndpointTests.cs
Backend.Tests/Authentication/AuthenticationHost.cs
Backend.Tests/Authentication/CredentialUniformityTests.cs
Backend.Tests/Authentication/CurrentAuthorizationTests.cs
Backend.Tests/Authentication/DataProtectionFailures.cs
Backend.Tests/Authentication/DataProtectionRecovery.cs
Backend.Tests/Authentication/DataProtectionRestart.cs
Backend.Tests/Authentication/DataProtectionTests.cs
Backend.Tests/Authentication/DataProtectionTiming.cs
Backend.Tests/Authentication/EditorialIdentityTests.cs
Backend.Tests/Authentication/EditorialPipeline.cs
Backend.Tests/Authentication/EditorialPipelineTests.cs
Backend.Tests/Authentication/IndividualSessionTests.cs
Backend.Tests/Authentication/InteractiveRecoveryTests.cs
Backend.Tests/Authentication/LockoutRestartTests.cs
Backend.Tests/Authentication/LockoutTests.cs
Backend.Tests/Authentication/LoginConcurrencyTests.cs
Backend.Tests/Authentication/LoginWindowTests.cs
Backend.Tests/Authentication/ProvisioningRejectionTests.cs
Backend.Tests/Authentication/RecoveryTransactionTests.cs
Backend.Tests/Authentication/RestoredRecoveryTests.cs
Backend.Tests/Authentication/SecurityTransactionTests.cs
Backend.Tests/Authentication/SessionPersistenceTests.cs
Backend.Tests/BakedWithLove.Api.Tests.csproj
Backend.Tests/Catalog/ProductEntryTests.cs
Backend.Tests/Data/AdministrativeSessionCleanupTests.cs
Backend.Tests/Data/AdministrativeSessionMigrationTests.cs
Backend.Tests/Data/CatalogSchema.cs
Backend.Tests/Data/IdentityMigrationCatalog.cs
Backend.Tests/Data/IdentityMigrationIntegrity.cs
Backend.Tests/Data/IdentityMigrationRollback.cs
Backend.Tests/Data/IdentityMigrationTests.cs
Backend.Tests/Data/MigrationTests.cs
Backend.Tests/Data/PublicSequenceTests.cs
Backend.Tests/Data/RelationalSchemaTests.cs
Backend.Tests/Data/RevisionRoundTripTests.cs
Backend.Tests/Data/SqliteBackupTests.cs
Backend.Tests/Data/SqliteSettingsTests.cs
Backend.Tests/Data/StorageReadinessTests.cs
Backend.Tests/Publishing/MenuRevisionTests.cs
Backend.Tests/Scheduling/BusinessScheduleTests.cs
Backend.Tests/Scheduling/InvalidScheduleTests.cs
Backend/Data/AdministrativeSessionCleanup.cs
Backend/Data/BakedWithLoveDbContext.cs
Backend/Data/Configurations/CatalogConfiguration.cs
Backend/Data/Configurations/IdentityConfiguration.cs
Backend/Data/Configurations/RevisionConfiguration.cs
Backend/Data/Configurations/ScheduleConfiguration.cs
Backend/Data/Configurations/SchemaGuards.cs
Backend/Data/Entities/AdministrativeSession.cs
Backend/Data/Entities/CatalogRows.cs
Backend/Data/Entities/Revision.cs
Backend/Data/Migrations/20261215013445_InitialCatalogPersistence.cs
Backend/Data/Migrations/20261215013445_InitialCatalogPersistence.Designer.cs
Backend/Data/Migrations/20261216002831_AddAdministrativeIdentity.cs
Backend/Data/Migrations/20261216002831_AddAdministrativeIdentity.Designer.cs
Backend/Data/Migrations/20261216002831_AddAdministrativeIdentity.Guards.cs
Backend/Data/Migrations/20261216002831_AddAdministrativeIdentity.Rebuild.cs
Backend/Data/Migrations/20261219003742_AddAdministrativeSessions.cs
Backend/Data/Migrations/20261219003742_AddAdministrativeSessions.Designer.cs
Backend/Data/Migrations/BakedWithLoveDbContextModelSnapshot.cs
Backend/Data/ProvisioningDatabase.cs
Backend/Data/PublicSequence.cs
Backend/Data/RevisionMapping.cs
Backend/Data/SqliteStorage.cs
Backend/Data/StorageReadiness.cs
Backend/Features/Authentication/AdministrativeRecovery.cs
Backend/Features/Authentication/AdministratorProvisioning.cs
Backend/Features/Authentication/ApplicationUser.cs
Backend/Features/Authentication/AuthenticationEndpoints.cs
Backend/Features/Authentication/EditorialAccess.cs
Backend/Features/Authentication/EditorialAuthentication.cs
Backend/Features/Authentication/EditorialDataProtection.cs
Backend/Features/Authentication/EditorialIdentity.cs
Backend/Features/Authentication/EditorialLogin.cs
Backend/Features/Authentication/EditorialPassword.cs
Backend/Features/Authentication/EditorialSecurityChanges.cs
Backend/Features/Authentication/EditorialSessions.cs
Backend/Features/Authentication/EditorialSessionValidator.cs
Backend/Features/Authentication/GuardedProtectionProvider.cs
Backend/Features/Authentication/KeyRingAvailability.cs
Backend/Features/Authentication/KeyRingInspection.cs
Backend/Features/Authentication/LoginLimits.cs
Backend/Features/Authentication/LoginWindows.cs
Backend/Features/Authentication/ProtectedKeyRepository.cs
Backend/Features/Authentication/ProtectionStorage.cs
Backend/Features/Authentication/RecoveryConsole.cs
Backend/Features/Authentication/RecoveryTokenProvider.cs
Backend/Features/Authentication/RingInventory.cs
Backend/Features/Authentication/SessionAntiforgery.cs
Backend/Features/Availability/Availability.cs
Backend/Features/Catalog/ProductEntry.cs
Backend/Features/Publishing/MenuDraft.cs
Backend/Features/Publishing/MenuRevision.cs
Backend/Features/Scheduling/BusinessSchedule.cs
Backend/Features/Scheduling/ServiceDay.cs
dev.ps1
docs/API-DTO.md
docs/INC-S6-001.md
docs/SPRINT-07.md
docs/sql/T07-B1/AddAdministrativeIdentity.Down.sql
docs/sql/T07-B1/AddAdministrativeIdentity.Up.sql
docs/sql/T07-B2/AddAdministrativeIdentity.Down.sql
docs/sql/T07-B2/AddAdministrativeIdentity.Up.sql
```

</details>

<details>
<summary>Modificados (15)</summary>

```text
.github/workflows/ci.yml
.gitignore
AGENTS.md
Backend/BakedWithLove.Api.csproj
Backend/Program.cs
docs/API-CONTRACTS.md
docs/ARQUITECTURA.md
docs/DEMO-VISUAL.md
docs/DEUDA-TECNICA.md
docs/MODELO-DATOS.md
docs/ROADMAP.md
docs/SPRINT-06.md
docs/VALIDACION.md
Frontend/vite.config.ts
README.md
```

</details>
