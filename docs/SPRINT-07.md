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

**Avance del bloque A.** T01 y T02 documentadas y verificadas con las salvedades anteriores. T03 a T08 pendientes. El único endpoint implementado sigue siendo GET /api/health.
