# BakedWithLove · Roadmap

El [Sprint 1](SPRINT-01.md) está cerrado. El [Sprint 2](SPRINT-02.md) se integró mediante el [PR 1](https://github.com/HenC1709/BakedWithLove/pull/1) con CI correcta. Falta comprobar el bloqueo ante fallos en main. El [Sprint 6](SPRINT-06.md) completó localmente sus ocho tareas, incluidas las pruebas comerciales pendientes del [Sprint 3](SPRINT-03.md).

## Calidad y entrega desde el Sprint 2

En cada sprint se reserva tiempo antes del cierre para revisar el código tocado. Si hay duplicación, responsabilidades mezcladas o dependencias innecesarias, cubrir el comportamiento con pruebas y refactorizar en cambios pequeños. Registrar en docs las pruebas antes y después, las incidencias y las decisiones. Si se aplaza una mejora, anotar el riesgo y el sprint de revisión. Si no hace falta refactorizar, dejar constancia del motivo.

| Desde | Herramienta | Comprobación automática en cada PR |
|---|---|---|
| S2 | GitHub Actions | Instalar con npm ci, ejecutar ESLint, compilar TypeScript, Vite y .NET Release, levantar la API y verificar el estado y JSON de /api/health. |
| S2 | Playwright | Comprobar navegación, salto al contenido, foco y desbordamiento en móvil y escritorio. |
| S6 T2 | Vitest | Probar selección de franja, límites horarios y ausencia de datos en el cliente. |
| S4 a S6 | Playwright | Ampliar el recorrido con dimensiones antes y después de la carga, consentimiento, rechazo, recarga, bloqueo de rastreo y demo completa. |
| S7 a S9 | xUnit y WebApplicationFactory | Probar validación de cambios, permisos de publicación, reglas horarias y respuestas HTTP. Verificar la integración desde Playwright. |
| S10 en adelante | xUnit y Playwright | Rechazar cambios de contenido inválidos y verificar que una publicación autorizada aparece en la carta. |

Incorporar cada herramienta cuando exista el primer caso que deba cubrir. Mantener manuales la revisión editorial con Daniel, la prueba con lector de pantalla, el zoom y las comprobaciones en dispositivos físicos.

La CI debe informar resultados en cada PR. La protección efectiva requiere configurar esos controles como obligatorios en la rama de destino de GitHub y verificar el bloqueo con un control fallido. Registrar por separado la ejecución local y la evidencia remota. Desde S11, preparar despliegues a pruebas desde una versión validada con aprobación manual. Producción requiere autorización expresa en S16.

## Actualización de la carta

La [evaluación de gestión de la carta](GESTION-CARTA.md) recoge los requisitos de Daniel. Se propone un editor privado responsive. El agotado visible y manual se gestiona por lote sin publicar borradores. El retiro oculta el producto. La edición incluye precios, fotos y horarios especiales.

Se aplazan campañas programadas, importación desde Excel y delegación. El MVP público excluye reservas, pedidos en línea, cuentas de clientes y pagos electrónicos. Los datos pendientes se omiten o se identifican como provisionales.

## Sprint 1 · Base técnica

1. Crear estructura y exclusiones.
2. Planificar los 16 sprints.
3. Definir sistema editorial.
4. Preparar React, Vite, TypeScript y lint.
5. Levantar Minimal API.
6. Aplicar variables y animación CSS base.
7. Integrar en local y documentar arquitectura.
8. Validar y cerrar.

## Sprint 2 · Estructura pública e integración continua

1. Configurar GitHub Actions para los PR y definir controles obligatorios.
2. Cerrar requisitos de actualización con Daniel y comparar soluciones.
3. Definir Inicio, Nuestra carta, Galería, Nuestra historia y Contacto en ese orden.
4. Construir la estructura semántica y la cabecera responsive.
5. Implementar navegación accesible y salto al contenido.
6. Preparar el pie de página sin enlaces vacíos.
7. Automatizar el recorrido con Playwright e integrarlo en CI.
8. Revisar accesibilidad, refactorizar lo necesario y registrar los resultados.
9. Crear y verificar el `README.md` en la raíz del proyecto y documentar el cierre del sprint.

## Sprint 3 · Carta por horarios

1. Resolver fecha y hora del establecimiento en America/Bogota.
2. Configurar el horario semanal y las excepciones por fecha.
3. Calcular la franja activa sin huecos ni solapamientos.
4. Modelar cinco categorías y las 13 fichas preliminares con 34 asignaciones de franja.
5. Activar Nuestra carta y permitir selección automática, manual y vista completa.
6. Presentar la mañana respetando la apertura del domingo.
7. Presentar mediodía y tarde sin ocultar la carta al cerrar.
8. Probar límites, excepciones y franjas vacías con Vitest y Playwright, integrar en CI y documentar.

## Sprint 4 · Productos y galería

1. Registrar los acuerdos de [productos y galería](SPRINT-04.md).
2. Completar tarjetas con precio en COP, descripción, disponibilidad y detalles.
3. Distinguir carga, foto visible, ausencia y fallo en la misma caja 4:3.
4. Maquetar la galería adaptable.
5. Filtrar por categoría, ocultar categorías vacías y destacar fotos.
6. Ampliar fotos con teclado, Escape, retorno del foco y controles táctiles.
7. Optimizar carga, comprobar movimiento reducido y medir CLS durante el reemplazo.
8. Automatizar pruebas, validar rendimiento y documentar el cierre.

## Sprint 5 · Historia, contacto y privacidad

Ocho tareas completadas localmente. Ver [cierre y comprobaciones](SPRINT-05.md). Los documentos permanecen en borrador.

1. Registrar el [alcance aprobado](SPRINT-05.md) y diseñar la trayectoria familiar y la visión 2030.
2. Integrar historia, contacto, servicios, horarios y los cinco destinos. Mantener inactivos los canales pendientes.
3. Inventariar tecnologías.
4. Bloquear seguimiento opcional por defecto.
5. Mostrar el banner solo si hay una finalidad opcional que requiera autorización. Permitir aceptar y rechazar.
6. Persistir decisión en localStorage y permitir cambiarla.
7. Enlazar Política de Privacidad, Política de Cookies y Términos y Condiciones en el pie con borradores identificados.
8. Probar ausencia de avisos innecesarios, recarga, rechazo, retirada y almacenamiento bloqueado. Documentar el cierre.

## Sprint 6 · HITO · Demo visual funcional

Ocho tareas completadas. Daniel aprobó la demostración por PDF y la CI del PR pasó tras la corrección de CLS. Consultar el [guion de demostración](DEMO-VISUAL.md) y los [resultados y límites](SPRINT-06.md).

1. Registrar la [auditoría y línea base](SPRINT-06.md) y priorizar la [deuda técnica](DEUDA-TECNICA.md).
2. Automatizar las reglas de horario, excepciones, visibilidad y selección manual en CI.
3. Automatizar la galería, sus filtros, el visor, el zoom y el retorno del foco.
4. Revisar los cinco destinos, teclado, movimiento reducido, accesibilidad y diseño adaptable.
5. Medir rendimiento y CLS, inspeccionar red y consentimiento, refactorizar según evidencia.
6. Planificar contratos, datos, publicación y pruebas de la Minimal API sin implementar el backend comercial.
7. Ensayar la demo de carta, galería, historia, visión, contacto y tres borradores legales. Declarar datos pendientes.
8. Documentar el recorrido reproducible, validaciones de CI y pendientes para S7–S10.

## Sprint 7 · Datos y acceso editorial

Inicio autorizado el 14 de diciembre de 2026. [Inventario, criterios y avance](SPRINT-07.md).

1. Inventariar datos aprobados y verificar precios finales en COP con impuestos incluidos.
2. Validar los [contratos](API-CONTRACTS.md) de producto, galería y contenido editorial contra el [modelo de datos](MODELO-DATOS.md).
3. Modelar productos y franjas con relación de muchos a muchos.
4. Separar disponibilidad, borradores y versiones publicadas.
5. Modelar horarios habituales y excepciones por fecha.
6. Preparar persistencia, migraciones y almacenamiento de fotos.
7. Configurar autenticación privada para Daniel y permisos de edición.
8. Documentar contratos y probar acceso denegado con xUnit.

## Sprint 8 · API de catálogo y publicación

1. Exponer la última carta publicada filtrada por franja.
2. Validar y guardar borradores privados.
3. Mostrar diferencias y publicar la versión revisada.
4. Implementar retiro y archivo de fichas.
5. Cambiar disponibilidad individual y masiva con confirmación y reversión.
6. Detectar conflictos entre dispositivos y registrar operaciones.
7. Restaurar versiones editoriales conservando la disponibilidad.
8. Probar contratos, errores, lotes y persistencia entre días.

## Sprint 9 · Carta pública y editor privado

1. Tipar respuestas y conectar el selector de franjas.
2. Cancelar consultas obsoletas y cubrir carga, vacío, error y reintento.
3. Integrar acceso privado y cierre de sesión.
4. Crear la edición tabular de productos y precios.
5. Implementar selección múltiple y reactivación manual desde móvil.
6. Incorporar alta, retiro, recuperación y edición de las franjas asignadas a cada producto.
7. Integrar revisión, publicación e historial.
8. Probar cambios simultáneos desde computador y teléfono con Playwright.

## Sprint 10 · Contenido aprobado

1. Verificar permisos de fotos.
2. Permitir carga y sustitución de imágenes con validación y optimización.
3. Redactar alternativas.
4. Servir galería.
5. Integrar imágenes con dimensiones explícitas.
6. Incorporar hitos validados y visión aprobada.
7. Editar horarios de apertura y servicio con excepciones para festivos.
8. Comprobar imagen fallida y CLS, y ensayar cambios de precio, altas y retiros.

## Sprint 11 · Entorno de pruebas

1. Elegir alojamiento autorizado.
2. Separar configuración.
3. Configurar HTTPS.
4. Restringir acceso.
5. Desactivar indexación y configurar copia pública estática actualizada tras cada cambio.
6. Configurar en GitHub Actions el despliegue aprobado a pruebas desde una compilación validada.
7. Ensayar reversión y recuperación de base y fotos desde respaldo externo.
8. Validar acceso denegado y simular fallos del editor, API y alojamiento.

## Sprint 12 · HITO · Acceso de pruebas al cliente

1. Desplegar candidato autorizado.
2. Verificar URL restringida.
3. Comprobar versión de API.
4. Habilitar acceso individual de Daniel.
5. Coordinar entrega autorizada del acceso.
6. Confirmar entrada y recorrido desde móvil.
7. Ejecutar con Daniel las [pruebas de autonomía](GESTION-CARTA.md#pruebas-de-aceptación) en computador y móvil.
8. Registrar observaciones y vencimiento.

## Sprint 13 · Ajustes de cliente

1. Clasificar comentarios.
2. Acordar prioridades.
3. Corregir navegación observada.
4. Ajustar franjas confirmadas.
5. Revisar textos.
6. Verificar recortes de fotos.
7. Repetir casos afectados.
8. Solicitar conformidad.

## Sprint 14 · Accesibilidad y rendimiento

1. Probar lector de pantalla.
2. Revisar orden de foco.
3. Comprobar zoom al 200 %.
4. Probar movimiento reducido.
5. Medir carga y CLS.
6. Revisar peso de recursos.
7. Corregir incidencias.
8. Registrar evidencias por navegador.

## Sprint 15 · Preparación de publicación

1. Validar textos legales con responsable.
2. Auditar consentimiento y revocación.
3. Verificar datos comerciales.
4. Confirmar dominio.
5. Revisar metadatos.
6. Probar compilación limpia.
7. Ensayar restauración de aplicación y carta por separado.
8. Registrar autorización o bloqueo.

## Sprint 16 · Entrega del MVP

1. Congelar versión aceptada.
2. Respaldar contenido.
3. Publicar solo con autorización.
4. Comprobar HTTPS y rutas.
5. Verificar carta en producción.
6. Probar consentimiento desde sesión limpia.
7. Revisar errores y decidir continuidad o reversión.
8. Entregar acceso editorial, guía de publicación y reversión, responsables y registro de versiones.
