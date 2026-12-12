# Sprint 2 · Estructura pública e integración continua

Cierre local del Sprint 2. Tareas 2 a 9 completadas en su alcance local. La tarea 1 tiene el [workflow de CI](../.github/workflows/ci.yml) preparado y verificado localmente. Actualización al inicio de S3. El [PR 1](https://github.com/HenC1709/BakedWithLove/pull/1) se fusionó en 65132f2. GitHub Actions confirmó Frontend y Backend correctos para e8cc113, incluidos Playwright y GET /api/health. Sigue pendiente verificar el bloqueo ante fallos en main.

| Tarea | Objetivo y alcance | Depende de | Criterio de aceptación |
|---|---|---|---|
| 1. CI para PR | Crear el flujo de GitHub Actions para frontend, API y salud HTTP. Identificar la rama destino y las reglas de protección. | S1 | Comandos reproducibles localmente. Para confirmar protección, evidenciar una ejecución correcta y un fallo que bloquee la integración en GitHub. |
| 2. Edición de la carta | Comparar opciones de publicación autónoma para cambios ocasionales. | Requisitos de Daniel | Registrar las decisiones de Daniel, comparar alternativas y separar los requisitos confirmados de la propuesta técnica y económica. |
| 3. Jerarquía | Acordar orden de lectura y mapa de destinos por sprint. | Destinos indicados por Daniel | Cada enlace previsto para S2 tiene destino comprobable. Los demás quedan documentados sin publicarse. |
| 4. Cabecera | Sustituir la muestra por una estructura React con cabecera, contenido principal y título único. | 3 | Nombre legible a 320 y 1440 px, un h1, idioma español y jerarquía coherente. |
| 5. Navegación | Añadir salto al contenido y enlaces acordados. Evitar un menú vacío si solo existe un destino. | 4 | Tab muestra el foco, Enter lleva al contenido y cada enlace alcanza su destino. Si hay menú desplegable, Escape lo cierra y devuelve el foco. |
| 6. Pie | Incorporar el cierre semántico con información aprobada. Reservar los textos legales para S5. | 5 | Footer legible en móvil y escritorio, sin enlaces ficticios ni datos comerciales supuestos. |
| 7. Pruebas | Incorporar Playwright para verificar en navegador lo que el compilador no puede comprobar. Integrarlo en el flujo de PR. | 6 | Casos de teclado, enlaces y ancho de documento a 320, 390, 768 y 1440 px. Un fallo devuelve código de salida distinto de cero. |
| 8. Revisión técnica | Revisar zoom al 200 %, movimiento reducido, contraste y componentes. Aplicar la revisión de refactorización del roadmap. | 7 | Registrar resultados locales y remotos, cambios internos, incidencias y pendientes. Repetir las pruebas afectadas tras cada ajuste. |
| 9. README y cierre | Crear `README.md` en la raíz con el propósito, estado del MVP, stack, requisitos, arranque en Windows, pruebas y enlaces a `docs/`. Registrar el cierre en este documento. | 8 | Verificar los comandos y enlaces relativos, distinguir funciones disponibles de las previstas y registrar los resultados y pendientes de cierre. |

La configuración remota de GitHub necesita permisos y autorización. El usuario gestiona ramas, commits y pushes. Mientras falte evidencia remota, la protección de PR seguirá pendiente de verificación.

## Tarea 2 · Requisitos comerciales cerrados

Daniel confirmó 45 productos estimados, varias franjas por ficha y edición desde computador y teléfono. Será el único responsable de publicación. Agotado permanece visible y exige reactivación manual, incluso tras cambiar el día. Retirado desaparece de la carta. La gestión de disponibilidad por lote, las fotos y los horarios especiales entran en el MVP. La programación de campañas queda aplazada.

La [evaluación técnica y económica](GESTION-CARTA.md) compara alternativas, explica la recuperación y fija las pruebas de aceptación. Se recomienda un editor propio. La aprobación de la solución y del presupuesto no se da por recibida. La prueba con Daniel sigue en S12.

## Tarea 3 · Mapa de navegación definido

Daniel indicó los cinco destinos y su orden. Proponemos una sola página con enlaces internos para que cada sección tenga una dirección compartible. La decisión de usar anclas es técnica. No depende de la herramienta editorial ni de la configuración remota de CI.

| Orden y destino | Ancla propuesta | Contenido | Activación prevista |
|---|---|---|---|
| 1. Inicio | `#inicio` | Presentación de BakedWithLove como café-restaurante. | S2, al construir la presentación en T4. |
| 2. Nuestra carta | `#carta` | Desayunos y postres de mañana, almuerzos, postres y bebidas de tarde. | S3 con la consulta por franja. S4 añade las tarjetas. |
| 3. Galería | `#galeria` | Platos y establecimiento. | S4 con muestra identificada y espacio reservado. S10 incorpora fotos autorizadas. |
| 4. Nuestra historia | `#historia` | Trayectoria 2021–2026 y visión hacia 2030 en la misma sección. | S5 con contenido confirmado o muestra explícita en la demo. |
| 5. Contacto | `#contacto` | Ubicación, horarios de apertura y medios de contacto aprobados. | S5 si hay información útil. Revisar faltantes en S6. |

### Reglas de implementación para T4 a T7

- En T4 se asignó `id="inicio"` al bloque de presentación e `id="contenido"` al main. El salto al contenido es una ayuda de teclado, fuera de los cinco destinos.
- En T5, si solo existe Inicio, usar el nombre de la marca para volver a la presentación. Evitar duplicar Inicio en un menú de un solo elemento. Al incorporar el segundo destino, mostrar el menú en el orden acordado, igual en móvil y escritorio.
- En T6 preparar el pie. En S5 incorporar Política de Privacidad, Política de Cookies y Términos y Condiciones cuando cada documento tenga destino propio. Mantenerlos fuera de la navegación principal.
- En T7 comprobar que cada ancla visible apunta a un único elemento, el salto mueve el foco al contenido y el orden de teclado coincide con el visual. Repetir al habilitar cada sección.
- La demo puede identificar contenido provisional. En la web pública se omiten destinos vacíos. No deducir horarios de apertura de las franjas de la carta. Daniel confirmó el [horario semanal](SPRINT-03.md) al preparar S3. Faltan dirección y medios públicos de contacto.

Quedan fuera del MVP las reservas, pedidos en línea, cuentas de clientes y pagos electrónicos.

## Tareas 4 a 6 · Estructura pública

| Tarea | Cambio | Evidencia local |
|---|---|---|
| 4. Cabecera | SiteHeader identifica el café. Introduction presenta las franjas sin fijar horas. App organiza los componentes y el documento conserva el español. | Un h1, un main con la presentación y el nombre completo en seis anchos. Revisión visual a 320 y 1440 px. |
| 5. Navegación | Saltar al contenido lleva al main. El nombre de la marca enlaza Inicio. El menú se ampliará al habilitar Nuestra carta. | Tab y Enter trasladaron el foco a cada destino. Clic comprobado en ambos enlaces. |
| 6. Pie | SiteFooter cierra la página con la marca y Volver arriba. El retorno apunta a la cabecera para acceder otra vez a la navegación. | Tercer enlace probado con teclado y clic. Ningún enlace legal sin destino. |

Tras cada tarea pasaron ESLint, TypeScript y Vite. Se ejecutaron pruebas puntuales en Chrome con Playwright disponible en el entorno, sin agregar dependencias ni modificar la CI. La suite permanente se incorporó en T7. Ver [evidencia de navegador](VALIDACION.md#sprint-2--tareas-4-a-6).

## Tarea 1 · Integración continua

El 12 de diciembre de 2026, GitHub confirmó que la rama predeterminada de HenC1709/BakedWithLove es `main`. La consulta de rama devolvió `protected: false` y la consulta de reglas aplicables no mostró reglas. No se modificó la configuración remota.

El [workflow de CI](../.github/workflows/ci.yml) separa los resultados de Frontend y Backend en dos trabajos de Ubuntu. Se ejecuta en PR hacia main y en grupos de integración. Cancela ejecuciones anteriores del mismo PR. Solo pide lectura del contenido, usa acciones oficiales fijadas por SHA y no despliega. Las pruebas de navegador corresponden a la tarea 7.

### Reproducción local

Desde la raíz en PowerShell 7, con Node 26, SDK .NET 10 y el puerto 5080 libre, ejecutar los bloques por separado.

```powershell
npm.cmd --prefix Frontend ci &&
    npm.cmd --prefix Frontend run lint &&
    npm.cmd --prefix Frontend run build &&
    npm.cmd --prefix Frontend exec -- playwright install chromium --only-shell &&
    npm.cmd --prefix Frontend run test:e2e
```

```powershell
dotnet restore Backend &&
    dotnet build Backend --configuration Release --no-restore &&
    pwsh -NoProfile -File ./scripts/Test-ApiHealth.ps1
```

La [prueba HTTP](../scripts/Test-ApiHealth.ps1) arranca la API compilada, espera el inicio y exige HTTP 200, contenido JSON y un objeto con el campo status igual a la cadena ok. Cierra su propio proceso incluso si falla. Para cambiar el puerto local, añadir `-Port 5081` al comando del script.

### Evidencia local

| Control | Resultado |
|---|---|
| actionlint 1.7.12 | YAML validado con salida 0. Herramienta temporal con SHA-256 comprobado. |
| npm ci, ESLint y build | Correctos con Node 26.13.1. |
| Restore y build Release | SDK 10.0.404, cero errores y advertencias. |
| GET /api/health | Respuesta real HTTP 200 y status ok. |
| Casos negativos | La prueba rechazó tres respuestas simuladas con status incorrecto, ausente o de tipo lista. También rechazó un puerto ocupado. |

El entorno restringido bloqueó la primera consulta de red. La consulta de lectura funcionó con acceso autorizado. Las comprobaciones locales se hicieron en Windows. Falta validar el ejecutor Ubuntu de GitHub.

### Comprobación remota

1. Ejecución correcta verificada en el PR 1, según el registro al inicio de este documento.
2. Con autorización, configurar en [las reglas de rama](https://github.com/HenC1709/BakedWithLove/settings/branches) una regla para main que exija PR y los controles Frontend y Backend de GitHub Actions. Revisar si hay excepciones de administrador antes de probar el bloqueo.
3. En un PR de prueba, comprobar que un fallo intencional y reversible impide integrar. Registrar el enlace y el motivo de bloqueo. Restaurar el cambio y registrar la ejecución correcta en el último SHA. No hace falta fusionar el PR.

Referencia de GitHub sobre [controles obligatorios y protección de ramas](https://docs.github.com/en/repositories/configuring-branches-and-merges-in-your-repository/managing-protected-branches/about-protected-branches).

## Tareas 7 a 9 · Cierre local

| Tarea | Estado | Evidencia |
|---|---|---|
| 7. Pruebas permanentes | Completa | Playwright en Frontend y en la definición de CI. actionlint devolvió 0. Un fallo intencional aislado devolvió 1 y se retiró. |
| 8. Revisión técnica | Completa | 24 casos correctos después de separar los recorridos de teclado. Zoom al 200 %, contraste y movimiento revisados. [Registro de pruebas](VALIDACION.md#sprint-2--pruebas-permanentes-y-revisión-técnica). |
| 9. README | Completa | [Guía en la raíz](../README.md) con arranque, pruebas, estructura y enlaces. Instalación limpia con npm ci, compilación de ambas aplicaciones y suite repetida con éxito. Inicio, API y proxy devolvieron HTTP 200. |

Se mantienen los límites de la revisión comercial anterior. El PR, la evidencia de GitHub Actions sobre Ubuntu y la verificación de protección de main quedan para el inicio del Sprint 3 por decisión del usuario. No se ha iniciado el trabajo de la carta por horarios.
