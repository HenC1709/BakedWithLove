# Sprint 7 · Datos y acceso editorial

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
