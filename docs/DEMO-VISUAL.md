# BakedWithLove · Guion de la demo del Sprint 6

Objetivo de T7. Mostrar a Daniel el recorrido público completo y comprobar los cambios de servicio sin depender de la hora de la reunión. Usa la compilación de T5 y las reglas de T2. El ensayo técnico no constituye aceptación del cliente ni despliegue.

## Preparar la sesión en Windows

Con las dependencias existentes y Chromium de Playwright disponibles, ejecutar desde la raíz en PowerShell. Si es una instalación nueva, seguir antes [Pruebas locales](../README.md#pruebas-locales). Dejar libres 4173 y 5186.

```powershell
Set-Location .\Frontend
npm.cmd run build
npm.cmd run test:e2e -- demo.spec.ts --workers=2
```

El [ensayo automatizado](../Frontend/tests/demo.spec.ts) usa Chromium a 320, 390, 768 y 1440 px. Se espera que los cuatro recorridos pasen sin excepciones de página, cookies ni peticiones externas. Playwright genera seis capturas por ancho en test-results/demo-*/. Copiarlas antes de otra ejecución si se quieren conservar. No se versionan. La prueba intercepta peticiones externas y falla si se intenta alguna.

Para mostrar la web manualmente después del ensayo, desde Frontend ejecutar `npm.cmd run dev` y abrir [la página local](http://127.0.0.1:5173/). La visita manual usa la hora real de Colombia. El reloj simulado solo afecta al navegador de pruebas. El sitio de demostración no necesita la API comercial.

## Recorrido para Daniel

| Paso | Mostrar y comprobar | Evidencia |
|---|---|---|
| 1 | Desde Inicio, identificar la marca y los otros cuatro destinos. El martes de ensayo 15/12/2026 a las 11:29:55 de Bogotá se destaca Mañana. Sin servicios opcionales no se pide permiso. | 01-inicio.png |
| 2 | Elegir Tarde. Cinco segundos después cambia el indicador a Mediodía y el filtro permanece en Tarde. Activar Seguir horario y comprobar las nueve fichas. | Prueba de reloj y selector |
| 3 | Abrir Información del producto en el cheesecake. Mostrar foto, precio y franjas de muestra, el latte agotado y una fotografía pendiente. | 02-producto.png |
| 4 | Avanzar a las 19:00. Se muestra el cierre y Toda la carta con las 13 fichas compartidas. Se puede seguir consultando. | 03-cierre.png |
| 5 | Abrir Galería, filtrar Bebidas, ampliar, pulsar 2×, cerrar con Escape y recuperar el foco. Volver a Todas. | 04-visor.png |
| 6 | Revisar los seis años de historia, los huecos del archivo familiar y la visión 2030 como aspiración. | 05-historia.png |
| 7 | Revisar los siete horarios, las condiciones de acceso, la terraza y los servicios. Ningún canal pendiente funciona como enlace. | 06-contacto.png |
| 8 | Desde el pie, visitar Privacidad, Cookies y Términos. Revisar la advertencia de borrador y volver al pie desde cada uno. Volver arriba. | Prueba de navegación y borradores |

## Pendientes para el cliente

- La selección contiene 13 de los 45 productos estimados. Faltan la carta final, almuerzos, precios, disponibilidad, detalles alimentarios revisados e imágenes autorizadas. Las cuatro referencias de galería no son fotografías históricas.
- Solicitar las seis fotografías históricas, la dirección y los canales reales. Verificar identidad empresarial y textos legales con el profesional designado. El panel privado y la analítica no forman parte de este recorrido.
- Preguntar si Daniel distingue el servicio del filtro elegido, interpreta el agotado y los ejemplos, encuentra los horarios desde el teléfono y reconoce la identidad familiar. Registrar sus observaciones y prioridades del panel cuando se realice la reunión.

## Resultado del ensayo

El 13 de diciembre de 2026 pasaron los cuatro recorridos y se generaron 24 PNG. Se inspeccionaron capturas de Inicio, producto y visor a 390 px. Daniel revisó el PDF y respondió por escrito. Sus [observaciones](SPRINT-07.md) sustituyen la reunión prevista. Siguen pendientes dispositivos físicos y lector de pantalla real.
