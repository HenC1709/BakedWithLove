# Sprint 3 · Carta por horarios

Tareas 1 a 7 implementadas y verificadas localmente. T8 se retomó en [S6 T2](SPRINT-06.md). La propuesta visual de Henry se aplica a la selección preliminar de Daniel. Ver [validación](VALIDACION.md).

## Horario semanal confirmado

La fecha y la hora corresponden al establecimiento en Colombia. Usar `America/Bogota` aunque el visitante esté en otro país. La referencia anterior al almuerzo desde las 10:00 queda sustituida por las 11:30.

| Día | Apertura | Cierre | Mañana | Mediodía | Tarde |
|---|---|---|---|---|---|
| Lunes | Cerrado | Cerrado | Sin servicio | Sin servicio | Sin servicio |
| Martes | 08:00 | 19:00 | 08:00–11:30 | 11:30–15:00 | 15:00–19:00 |
| Miércoles | 08:00 | 19:00 | 08:00–11:30 | 11:30–15:00 | 15:00–19:00 |
| Jueves | 08:00 | 19:00 | 08:00–11:30 | 11:30–15:00 | 15:00–19:00 |
| Viernes | 08:00 | 20:00 | 08:00–11:30 | 11:30–15:00 | 15:00–20:00 |
| Sábado | 08:00 | 20:00 | 08:00–11:30 | 11:30–15:00 | 15:00–20:00 |
| Domingo | 09:00 | 18:00 | 09:00–11:30 | 11:30–15:00 | 15:00–18:00 |

Cada intervalo incluye el inicio y excluye el final. A las 11:30 comienza Mediodía. A las 15:00 comienza Tarde si el local sigue abierto. Al llegar al cierre termina el servicio, incluso si coincide con un cambio de franja.

## Cómo consultar la carta

Daniel pide destacar la franja actual y permitir consultar todas las demás a cualquier hora. Al cerrar, se mantiene el catálogo publicado completo con este aviso propuesto por él.

> Actualmente estamos cerrados. Puedes consultar nuestra carta y planificar tu próxima visita.

**Propuesta de interfaz.** En Nuestra carta, ofrecer Toda la carta, Mañana, Mediodía y Tarde. Al entrar durante el servicio, seleccionar la franja actual. Al entrar fuera del horario, seleccionar Toda la carta sin marcar ninguna franja como activa. Mostrar una sola ficha por producto en la vista completa.

Separar la franja de servicio del filtro elegido. Si a las 11:29 alguien consulta Tarde, a las 11:30 el indicador de servicio pasa a Mediodía y la persona sigue viendo Tarde. Ofrecer Volver a la franja actual mientras haya servicio. Al cerrar, el modo automático vuelve a la vista completa. En modo manual se conserva el filtro y se mantiene visible la opción Toda la carta. El aviso de cierre aparece en ambos modos.

Consultar otra franja no significa que el producto se sirva ahora. Un producto fuera de su franja no se considera agotado. Si faltan datos de una selección, mostrar un estado vacío con acceso a la vista completa. Cuando se active #carta, incorporar Inicio y Nuestra carta a la navegación prevista en el [Sprint 2](SPRINT-02.md).

## Excepciones por fecha

1. Resolver la fecha local de Colombia y buscar su excepción antes de consultar el día semanal. Un cierre total anula las franjas. Una apertura excepcional puede habilitar un lunes.
2. Aplicar los límites especiales de servicio si se indicaron. En caso contrario, conservar los cortes habituales de 11:30 y 15:00. Recortar cada franja al intervalo de apertura efectivo y omitir intervalos sin duración del servicio activo.
3. Exigir cobertura continua del horario abierto, sin huecos ni solapamientos. Una ampliación del almuerzo desplaza el inicio de Tarde. Una configuración inválida debe conservar la última publicación válida.
4. Cambiar al horario de la nueva fecha al llegar la medianoche local. Recalcular también al volver a una pestaña suspendida. El cambio horario nunca modifica el inventario.

Navidad cerrada, Nochebuena de 08:00 a 14:00, almuerzo ampliado el Día de la Madre, cierre por evento privado y lunes festivo abierto son ejemplos. Usarlos como escenarios de prueba. No registrar fechas reales ni recurrencias anuales sin una instrucción concreta. La edición privada de excepciones se implementará en S10.

## Selección preliminar de productos compartidos

| Producto | Mañana | Mediodía | Tarde |
|---|---|---|---|
| Croissant de mantequilla | Sí | No | Sí |
| Cheesecake de frutos rojos | Sí | Sí | Sí |
| Brownie artesanal | Sí | Sí | Sí |
| Tarta de zanahoria | Sí | No | Sí |
| Galletas de chocolate | Sí | No | Sí |
| Espresso | Sí | Sí | Sí |
| Cappuccino | Sí | Sí | Sí |
| Latte | Sí | Sí | Sí |
| Chocolate caliente | Sí | No | Sí |
| Limonada natural | Sí | Sí | Sí |
| Té frío | Sí | Sí | Sí |
| Agua mineral | Sí | Sí | Sí |
| Frappé de café | No | Sí | Sí |

Los 13 productos pertenecen a los 45 estimados. Las 34 asignaciones corresponden a 12 de mañana, 9 de mediodía y 13 de tarde. Los totales solo describen esta selección. Las fichas definitivas, precios, descripciones, categorías individuales y fotografías siguen pendientes. No completar los huecos con productos ficticios.

Usar un identificador único por producto. Las cinco categorías se conservan según [Gestión de la carta](GESTION-CARTA.md). La categoría y las franjas son datos distintos. Agotado se comparte entre franjas y persiste hasta una reactivación manual. Un retiro excluye la ficha de todas las vistas públicas. Daniel podrá reasignar franjas desde el editor sin duplicar productos ni cambiar su disponibilidad.

## Ocho tareas y criterios de aceptación

| Tarea y alcance | Depende de | Evidencia requerida |
|---|---|---|
| 1. Resolver fecha y hora colombianas con Intl | Zona confirmada | Un mismo instante produce el mismo día y hora con navegadores en zonas distintas, incluso cerca de medianoche. |
| 2. Configurar la semana y las excepciones por fecha | 1 | Los siete días coinciden con la tabla. Una fecha especial puede cerrar, abrir o acortar la jornada. |
| 3. Calcular el servicio actual | 2 | Una sola franja durante la apertura y ninguna al cierre. Los cambios de hora y fecha respetan los cortes efectivos. |
| 4. Modelar categorías, productos y franjas | 3 | Trece fichas preliminares, 34 asociaciones, sin duplicados. Probar agotado, borrador y retirado sin atribuir estados inventados a la carta real. |
| 5. Habilitar Nuestra carta y el selector accesible | 4 | Navegación y teclado operativos. La consulta manual no altera el horario ni impide volver a la vista completa. |
| 6. Presentar la mañana | 5 | Mostrar únicamente información aportada. El domingo a las 08:59 el local está cerrado y a las 09:00 comienza Mañana. |
| 7. Presentar mediodía y tarde | 6 | Respetar los cortes y las asignaciones. La ficha del croissant no figura al mediodía y la del frappé no figura por la mañana. |
| 8. Probar, revisar y documentar | 7 | Vitest para reglas y límites. Playwright para navegación, selección manual, cambio de hora, cierre y estado vacío. Integrar en CI y registrar resultados. |

## Casos límite adicionales

- Martes a las 07:59, 08:00, 11:29, 11:30, 14:59, 15:00, 18:59 y 19:00. Comprobar ambos lados de cada corte.
- Viernes y sábado a las 19:00 sigue Tarde. A las 20:00 la carta sigue accesible con el local cerrado. El domingo cierra a las 18:00.
- Lunes ordinario cerrado frente a lunes con apertura excepcional. Comprobar que el martes recupera su horario.
- Cierre excepcional a las 14:00. A las 13:59 queda Mediodía y a las 14:00 no hay franja activa. Tarde sigue disponible para consulta.
- Un producto compartido agotado permanece así incluso tras cambiar de día, reasignarlo o restaurar una versión editorial.
- Una franja sin resultados utiliza datos de prueba aislados. Los productos de otras franjas siguen accesibles desde la vista completa.

Las capturas de Henry adelantan a S3 la maqueta de las tarjetas y la reserva de espacio. S4 mantiene la galería, la simulación de carga completa y la medición de CLS. El almacenamiento, la API comercial y el editor pertenecen a S7–S10.

## Implementación de las tareas 1 y 2

- El [reloj del restaurante](../Frontend/src/services/restaurant-time.ts) utiliza Intl.DateTimeFormat con America/Bogota y ciclo de 00 a 23. getRestaurantTime acepta un instante o usa el reloj del dispositivo. Entrega date en YYYY-MM-DD, weekday de 0 (domingo) a 6 (sábado) y time en HH:mm. El cálculo del día de semana usa la fecha colombiana interpretada en UTC para evitar una segunda conversión a la zona del visitante. Un reloj de dispositivo incorrecto puede afectar a la hora calculada.
- La [semana y los cortes de servicio](../Frontend/src/data/business-hours.ts) se mantienen separados del [cálculo del horario diario](../Frontend/src/services/business-hours.ts). getBusinessHours recibe un instante y un mapa opcional de excepciones. Sin clave para esa fecha usa la semana habitual. Una clave con valor null indica cierre total. Para cambiar la jornada deben proporcionarse apertura y cierre juntos. En un día abierto se pueden cambiar solo los cortes del servicio.
- La función devuelve null para una fecha sin apertura o los cuatro límites horarios del día. No decide si el establecimiento está abierto en ese instante. Una jornada reducida puede terminar antes del corte de tarde. T3 usa estos límites para decidir qué franja está activa.
- Los errores de formato u orden generan RangeError. No hay excepciones reales cargadas, cambios de inventario, integración con la interfaz ni nuevas dependencias. La persistencia de la última publicación válida se resolverá con la API comercial.

## Tarea 3 · Servicio actual

El [motor de horarios](../Frontend/src/services/menu-schedule.ts) calcula la franja con getActiveSlot. Primero comprueba la apertura y el cierre efectivos. Dentro de la jornada compara la hora colombiana con los dos cortes. Devuelve morning, midday, afternoon o null si no hay servicio.

watchActiveSlot informa del estado inicial y solo notifica los cambios. Programa la siguiente comprobación al comienzo del minuto, pausa el temporizador al ocultarse la pestaña y recalcula al recuperarla. Devuelve una función para cancelar la suscripción. La interfaz aún no la utiliza.

## Tarea 4 · Fichas y disponibilidad

El [modelo de producto](../Frontend/src/models/product.ts) separa las cinco categorías de las franjas de servicio. La [selección de Daniel](../Frontend/src/data/shared-products.ts) contiene 13 fichas preliminares con identificadores locales y 34 asociaciones. ProductSelection permite consultar las asignaciones sin inventar categorías individuales ni existencias. Product añade categoría, publicación y disponibilidad para el catálogo comercial.

En las [consultas de productos](../Frontend/src/services/menu-products.ts), productsForSlot filtra por franja o devuelve todas las fichas con null. Para datos comerciales se usa getPublishedProducts, que exige publicación y conserva los agotados. Cada ficha tiene un único estado de disponibilidad compartido por sus franjas. La consulta no modifica ese estado.

La elección de diseño de T5 sigue abierta. No se modificaron componentes, estilos ni navegación.

## Tareas 5 a 7 · Carta interactiva

- **T5.** La marca conserva Inicio y el segundo enlace lleva a #carta. Dos destinos caben sin desplegable. [MenuSection](../Frontend/src/components/menu/MenuSection.tsx) escucha el servicio actual y separa la selección manual. El [selector](../Frontend/src/components/menu/TimeSlotSelector.tsx) usa cuatro radios nativos y la casilla Seguir horario. Tab entra al grupo, las flechas cambian la consulta y Espacio activa la casilla. Una selección manual, incluida Toda la carta, permanece hasta reactivar el seguimiento o recargar la página.
- **T6.** La mañana muestra las 12 fichas correspondientes. La categoría es una agrupación visual provisional. En la vista de mañana se agrupan croissant, tarta y galletas en Desayunos, cheesecake y brownie en Postres matutinos, además de siete bebidas.
- **T7.** Mediodía presenta nueve fichas, entre ellas el frappé. Falta recibir los platos de almuerzo. Tarde presenta las 13 fichas compartidas en dos grupos. Al cerrar se muestra el aviso de Daniel y, en automático, la carta completa sin duplicados.

[MenuGroups](../Frontend/src/components/menu/MenuGroups.tsx) organiza la muestra por contexto. La agrupación puede variar entre filtros y debe reemplazarse por la clasificación comercial al recibirla. [ProductCard](../Frontend/src/components/menu/ProductCard.tsx) acepta descripción, foto, precio formateado y disponibilidad opcionales. Los nombres y franjas proceden de Daniel. Las barras neutras reservan el espacio para precios pendientes. La etiqueta Agotado solo se muestra cuando el estado está confirmado. No se han publicado precios ni agotados ficticios.

El [Sprint 6](SPRINT-06.md) incorporó las pruebas permanentes de T8 sobre horario, excepciones, selección manual y franja vacía. Se verificaron localmente y se incluyeron en el flujo de CI.
