# Gestión de la carta de BakedWithLove

## Requisitos cerrados el 12 de diciembre de 2026

Daniel Martínez será el único autorizado a publicar en el MVP. Quiere editar varios precios desde un computador y cambiar la disponibilidad de uno o varios productos desde el teléfono. También actualizará fotos y horarios especiales. El posible acceso de un encargado queda para una ampliación posterior.

| Categoría | Productos estimados |
|---|---:|
| Desayunos | 8 |
| Postres matutinos | 6 |
| Almuerzos gourmet | 10 |
| Postres de tarde | 9 |
| Bebidas | 12 |
| Total | 45 |

Las cantidades sirven para dimensionar y probar la interfaz. No son límites ni fichas de productos reales. Una bebida o un postre puede aparecer en varias franjas con una sola ficha.

## Propuesta técnica para el MVP

Recomendamos un editor privado dentro de la misma aplicación React y .NET. La elección del proveedor y el presupuesto son propuestas del equipo, pendientes de aceptación comercial.

| Opción | Cómo se usa | Trabajo inicial y mantenimiento |
|---|---|---|
| Hoja de cálculo privada con publicación | Daniel edita filas, revisa los cambios y pulsa Publicar. | Reutiliza una herramienta conocida si Daniel ya trabaja con hojas. Hay que conectar la hoja con .NET, proteger el acceso y mantener esa conexión. |
| Editor privado de una pantalla | Daniel busca un producto, cambia el precio o lo retira. Para añadir uno, completa un formulario. | Requiere construir la pantalla y gestionar el acceso. Reduce errores de columnas y puede resultar más cómodo desde el teléfono. |
| Gestor de contenidos alojado | Daniel edita una ficha y publica desde el servicio elegido. | Requiere configurar los campos y conectar el servicio. Hay que revisar cuotas, exportación de datos y posibles pagos recurrentes. |

La edición tabular conserva la facilidad que Daniel encuentra en Excel. El editor propio permite seleccionar varios productos en el teléfono, reemplazar fotografías y gestionar excepciones de horario sin sincronizar dos fuentes de datos. La primera versión excluye la importación de Excel, la delegación y la publicación programada de precios o productos. Los horarios excepcionales por fecha sí forman parte del MVP.

## Qué ve el cliente

| Situación | Carta pública | Acción de Daniel |
|---|---|---|
| Producto nuevo en borrador | Oculto | Revisar y publicar |
| Publicado y disponible | Visible en sus franjas | Marcar como agotado |
| Publicado y agotado | Visible en sus franjas con texto «Agotado» | Reactivar manualmente |
| Retirado | Oculto en todas las franjas y en la galería vinculada al producto | Conservar la ficha archivada |

Un borrador sobre un producto existente conserva visible la versión publicada. Reactivar la disponibilidad nunca recupera un producto retirado. Si Daniel decide recuperar una ficha archivada, debe volver a publicarla expresamente.

## Dos operaciones independientes

1. **Editar la carta.** Daniel modifica precios, productos, fotos u horarios en un borrador. La API comprueba importes, moneda, datos obligatorios, imágenes y franjas. Daniel revisa las diferencias y confirma. Si algo falla, se indica qué corregir y sigue vigente la versión anterior. Restaurar una versión editorial requiere revisión y conserva la disponibilidad actual de los productos existentes.
2. **Cambiar disponibilidad.** Daniel selecciona uno o varios productos publicados, ve la cantidad y los nombres y confirma Agotado o Disponible. La API aplica el lote completo o lo rechaza si algún producto ha cambiado o se ha retirado. Registra el resultado y permite deshacerlo si no hubo cambios posteriores. Esta acción nunca publica borradores ni se revierte al cambiar el día.

Daniel confirmó una disponibilidad común a todas las franjas de cada producto. Desde el editor podrá cambiar las franjas de una ficha sin alterar ese estado. Ver [horarios y productos compartidos](SPRINT-03.md). Los horarios de apertura y las franjas de servicio se gestionan por separado. Una excepción por fecha prevalece sobre el horario habitual correspondiente. Al terminar, vuelve el horario habitual sin alterar los agotados.

## Diseño técnico propuesto

- Mantener React con TypeScript y Minimal API en .NET 10. Usar acceso privado para Daniel con ASP.NET Core Identity y comprobar permisos en el servidor. No habrá registro público.
- SQLite con EF Core en una instancia con disco persistente. Guardar una relación de varios productos a varias franjas y una disponibilidad independiente por identificador de producto. Revisar el almacenamiento si se requieren varias instancias o aumenta la escritura concurrente.
- Mantener fotos fuera del directorio de despliegue. Validar y preparar la nueva imagen antes de sustituir la referencia. Conservar las imágenes necesarias para restaurar versiones vigentes.
- Registrar autor, fecha y versión. Comprobar que la revisión aún sea actual antes de guardar para evitar que el computador sobrescriba cambios del teléfono.

## Qué ocurre ante un fallo

| Incidencia | Comportamiento que debe probarse |
|---|---|
| Error en una edición | Rechazar el lote, señalar el campo y mantener la publicación válida. |
| Se interrumpe la conexión al guardar | Indicar que falta confirmar el resultado. Al reconectar, consultar la versión guardada antes de reintentar. |
| Falla solo el editor o el acceso privado | La consulta pública sigue disponible mientras funcionen la API y el alojamiento. Daniel no puede publicar hasta recuperar el acceso. |
| Falla la API y sigue activo el servidor web | Servir una copia estática de la última carta pública con fecha de actualización y advertencia de posible desfase. Si no hay copia válida, mostrar un aviso de indisponibilidad. |
| Cae el servidor completo | La web y el panel pueden quedar fuera de servicio. Recuperar el servidor, la base y las fotos desde un respaldo comprobado. Podrían perderse cambios posteriores al último respaldo. |

Actualizar la copia pública tras cada publicación y cambio de disponibilidad mediante reemplazo completo del archivo. Excluir borradores y datos privados. Si falla la generación, conservar el archivo válido anterior, avisar al responsable y reintentar. Una retirada reciente podría seguir visible en una copia antigua. El respaldo para recuperación debe conservarse fuera del servidor y probarse junto con las fotos. La copia pública no sustituye ese respaldo.

## Coste mensual orientativo

Ejemplo en USD para una instancia Linux autogestionada. El [servidor básico de DigitalOcean de 2 GiB y 1 CPU](https://www.digitalocean.com/pricing/droplets) figura a 12 USD al mes. Las [copias diarias porcentuales](https://www.digitalocean.com/pricing/backups) añaden el 30 %, unos 3,60 USD. Subtotal de referencia de 15,60 USD mensuales o 187,20 USD por doce meses si las tarifas se mantienen.

Quedan fuera dominio, impuestos, mantenimiento, respaldo independiente adicional, posibles excesos de consumo y un entorno de pruebas permanente. El desarrollo inicial y el soporte se cotizan aparte. No se ha contratado infraestructura ni validado su capacidad con tráfico real. Una sola instancia reduce el gasto y deja un punto único de fallo.

## Pruebas de aceptación

- **S8.** Rechazar ediciones inválidas, accesos sin permiso y lotes en conflicto sin cambios parciales. Verificar que el cambio de día conserva Agotado.
- **S9.** Con un precio en borrador en el computador, agotar varios productos desde el teléfono. Verificar desde otra sesión el precio publicado y la etiqueta en todas sus franjas. Publicar el precio y comprobar que siguen agotados.
- **S10.** Probar sustitución fallida de foto, retiro de una ficha, horario festivo y retorno al horario habitual.
- **S11.** Simular cada fallo de la tabla, restaurar base y fotos en pruebas y registrar tiempo y pérdida de datos observados.
- **S12.** Daniel debe completar sin asistencia un cambio de varios precios, un alta, un retiro, agotado y reactivación en lote, cambio de foto y horario, y restauración de una publicación. Registrar su conformidad.
