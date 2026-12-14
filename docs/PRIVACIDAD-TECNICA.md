# Inventario técnico de privacidad

Sprint 5, tarea 3. Revisión local del 13 de diciembre de 2026. Este registro interno no sustituye los documentos públicos ni su revisión profesional.

| Componente | Finalidad y datos | Destino y conservación observada |
|---|---|---|
| React, Vite y CSS | Presentación y navegación mediante anclas. | HTML, JavaScript y estilos del mismo origen. La caché HTTP la gestiona el navegador. |
| Nunito y fotos WebP | Tipografía, carta, galería y ampliación. | Archivos locales. Sin solicitudes a proveedores de fuentes o de imágenes. |
| Horarios | Reloj del dispositivo y zona America/Bogota para seleccionar el servicio. | Cálculo local sin geolocalización. |
| Selección manual, filtros, zoom y detalles | Estado de la interfaz en React y controles HTML. | En memoria durante la visita. Sin identificadores de visitante ni envío de eventos. |
| Contacto | Horarios y canales pendientes. | Texto local sin mapas incrustados, formularios ni enlaces externos activos. |
| Minimal API | GET /api/health comprueba que responde el proceso. | Sin datos de carta ni almacenamiento de negocio. La web pública no invoca esta ruta. |
| Desarrollo y pruebas | Vite puede usar WebSocket para la recarga en desarrollo. Playwright y GitHub Actions validan el proyecto. | Herramientas de desarrollo, separadas de la compilación pública. |

## Evidencia antes de integrar el consentimiento

Se inspeccionaron Frontend/index.html, Frontend/src, vite.config.ts, package.json y Backend/Program.cs. No existe directorio Frontend/public. La búsqueda se repitió sobre las rutas existentes. No se identificaron etiquetas publicitarias ni servicios de estadísticas.

Se compiló con npm.cmd run build. En un contexto nuevo de Chromium sobre Vite Preview se observaron solicitudes, respuestas y WebSockets desde antes de abrir Inicio. Se recorrieron los cinco destinos, la carta completa, el detalle de producto y la ampliación de la primera foto. Se registraron diez rutas únicas del mismo origen (documento, JS, CSS, dos fuentes y cinco WebP), cero peticiones externas, cero WebSockets y cero respuestas con Set-Cookie.

Al terminar, el contexto no tenía cookies y estaban vacíos localStorage, sessionStorage, IndexedDB, Cache Storage y el registro de service workers. La comprobación de Cache Storage no incluye la caché HTTP. El resultado se limita a ese recorrido local.

## Antes de desplegar

Revisar proveedor, dominio, proxy, CDN, scripts inyectados, cabeceras, registros de acceso y errores, direcciones IP, destinatarios y plazos de conservación. Confirmar también la configuración del servidor .NET en el alojamiento definitivo. No se ha auditado infraestructura remota. Repetir el recorrido al cambiar proveedores o integraciones y antes de publicar.

Actualmente no hay finalidades opcionales autorizadas. No incorporar Google Analytics, Meta Pixel ni estadísticas propias. La persistencia de una decisión corresponde a T6.

## Bloqueo y aviso condicional

La [configuración](../Frontend/src/data/optional-services.ts) es una lista vacía. Cada servicio deberá indicar su nombre y finalidad. Su función de inicio debe cargar el proveedor solo al ejecutarse y devolver una función de limpieza. No incluir etiquetas de terceros en el HTML ni importaciones con efectos al declarar servicios. El [control de activación](../Frontend/src/services/consent.ts) solo gobierna las integraciones registradas. No intercepta código externo que alguien añada por otra vía.

El [aviso](../Frontend/src/components/ConsentBanner.tsx) aparece bajo la navegación si la lista tiene servicios y no se ha decidido. Se puede ignorar y navegar. La decisión es conjunta para la lista. Antes de habilitar proveedores, revisar las finalidades y si hacen falta opciones separadas.

## Persistencia desde T6

Sin servicios configurados no se lee ni escribe la preferencia y no aparecen el aviso ni el botón de configuración. Con servicios, [useConsent](../Frontend/src/services/useConsent.ts) guarda en localStorage la clave bakedwithlove.consent.v1 con la decisión y la lista ordenada de nombres y finalidades. Sin caducidad automática. Cambiar esa lista o encontrar datos ilegibles devuelve el estado pendiente. La primera decisión lleva a Inicio. Configurar cookies permite cambiarla desde el pie y devuelve allí el foco. El evento storage sincroniza pestañas.

Al retirar, React ejecuta las funciones de limpieza de los servicios. Cada futuro proveedor debe definir cómo detener sus propias conexiones y limpiar sus datos. Si falla la escritura, se bloquea la activación, se intenta borrar el valor anterior y se informa al visitante. Si el navegador impide también el borrado no se puede garantizar la eliminación de un permiso anterior al recuperar el almacenamiento.

## Evidencia de T4 y T5

1. Una prueba aislada con Node 26 verificó lista vacía, bloqueo en espera, rechazo y decisiones inválidas, inicio tras aceptación y limpieza. Se simularon fallos al iniciar y detener un servicio y se comprobó que los demás continuaron.
2. En Chromium se interceptó en memoria el módulo de configuración de Vite en desarrollo. El único servicio de ensayo incrementaba un contador local al iniciar. A 320 y 390 px se tocó cada opción en contextos independientes. A 768 y 1440 px se usaron Tab y Enter. Las ocho combinaciones pasaron, sin desbordamiento, con botones de igual ancho y al menos 44 px de alto. Antes de actuar y tras rechazar se registraron cero inicios. Tras aceptar se registró uno. En ambos casos desapareció el aviso, el foco llegó a Inicio y los almacenes web siguieron vacíos.
3. Se repitió la auditoría inicial con la compilación normal. El aviso quedó fuera del DOM, se observaron las mismas diez rutas locales y no se detectaron solicitudes externas ni almacenamiento nuevo. La simulación no forma parte de la aplicación.
