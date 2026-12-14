# Sprint 5 · Historia, contacto y privacidad

Daniel Martínez aprobó el inicio el 13 de diciembre de 2026. El [roadmap](ROADMAP.md) mantiene ocho tareas. La primera entrega comprende T1 y T2.

| Objetivo | Alcance y dependencia | Criterio verificable |
|---|---|---|
| T1. Definir contenido y diseño | Respuestas y aprobación de Daniel. Separar hechos, aspiraciones y datos pendientes. | Seis hitos y fotos previstas, visión diferenciada y límites de la futura edición registrados. |
| T2. Integrar la presentación pública | T1, horarios de S3 y navegación de S4. | Cinco destinos accesibles por teclado, seis espacios sin fotos inventadas, siete días, servicios precisos y cero destinos de contacto simulados. |
| T3. Inventariar tecnologías | Revisar red, almacenamiento, frontend, API y alojamiento conocido. | Registrar finalidad y tercero de cada uso y las incógnitas del despliegue. |
| T4. Controlar tecnologías opcionales | Inventario T3. | Sin autorización no se carga ninguna integración opcional. |
| T5. Condicionar el aviso | T4 y configuración de finalidades. | Sin servicios opcionales no aparece. Probar aceptar y rechazar con una configuración de ensayo. |
| T6. Permitir cambios | T5 y localStorage. | Recordar decisiones, permitir retirarlas y mantener el bloqueo ante errores. |
| T7. Preparar tres documentos | T3 y datos empresariales verificados. | Enlaces propios a privacidad, cookies y términos, identificados como borradores pendientes de revisión profesional en Colombia. |
| T8. Verificar y documentar | T1–T7. | Probar navegación, recarga, rechazo, retirada, red y almacenamiento bloqueado. Registrar resultados y pendientes. |

## Relato y archivo familiar

Laura Mendoza desarrollaba recetas y se ocupaba de la repostería. Daniel Martínez atendía al público, compraba los ingredientes y administraba el negocio. Ambos siguen participando. El nombre refleja el tiempo, la atención y el cariño en la elaboración. Conservar la voz cercana de los fundadores, sin citas atribuidas.

| Año | Hito confirmado | Foto que seleccionará Daniel |
|---|---|---|
| 2021 | En septiembre empiezan los encargos familiares en casa | Primeros postres |
| 2022 | Apertura del primer local | Inauguración |
| 2023 | Café de especialidad y desayunos artesanales | Primera máquina de espresso |
| 2024 | Ampliación y almuerzos gourmet | Ampliación del local |
| 2025 | Consolidación del equipo y renovación de la carta | Equipo |
| 2026 | Comienzo de la digitalización y desarrollo de la web | Establecimiento actual |

Diseño editorial con años en rojo tomate, lista cronológica y huecos estáticos 4:3. No reutilizar referencias de la galería como archivo histórico. Separar la visión 2030 en una franja propia. Aspiraciones de reconocimiento regional, crecimiento responsable, formación y apoyo local sin prometer nuevas sedes ni fechas.

## Visita y canales

La maqueta identifica Caobos, San José de Cúcuta, Norte de Santander, Colombia, como ubicación provisional. Falta confirmar dirección, enlace de Maps, teléfono, WhatsApp Business, correo, Instagram y Facebook. Solo mostrar sus nombres y estado. WhatsApp quedará en Contacto, sin botón flotante. Los correos de ejemplo no son operativos. Baked With Love S.A.S. es una denominación provisional. Faltan NIT y datos legales definitivos.

## Resultado de T1 y T2

T1 y T2 completadas. Se verificaron las ocho tareas y los seis acontecimientos contra la respuesta del fundador. [La historia](../Frontend/src/components/Story.tsx) utiliza [datos locales](../Frontend/src/data/story.ts) con identificadores independientes del año y la fotografía. Los textos son una adaptación editorial de la respuesta de Daniel. Faltan las fotos históricas. La visión queda fuera de la lista de hechos.

[Contacto](../Frontend/src/components/Contact.tsx) lee el horario semanal de la carta y muestra la semana de lunes a domingo. El horario es habitual y no sustituye al cálculo de excepciones del servicio activo. La marca enlaza con Inicio. La navegación conserva cuatro enlaces visibles, distribuidos en dos filas en teléfonos pequeños. Los canales pendientes se presentan como texto sin interacción.

En Windows, desde Frontend, pasaron npm.cmd run lint, npm.cmd run build y npm.cmd run test:e2e. Playwright ejecutó 48 pruebas en Chromium a 320, 390, 768 y 1440 px, incluidos los enlaces nuevos mediante Tab y Enter. El servidor emitió una advertencia de color de consola por NO_COLOR y FORCE_COLOR sin impacto en las pruebas.

En una comprobación adicional sobre la compilación a esos anchos y 1024 px se verificaron seis años ordenados, seis marcadores estáticos, ausencia de imágenes históricas y botones o enlaces de contacto, siete horarios correctos y ausencia de desbordamiento horizontal. Se revisaron capturas de la historia en móvil y del contacto en escritorio. No se probó en dispositivos físicos ni se repitió el verificador visual del Sprint 4. No se añadieron paquetes.

## Resultado de T3 a T5

T3, T4 y T5 completadas el 13 de diciembre de 2026. El [inventario y las verificaciones](PRIVACIDAD-TECNICA.md) describen el recorrido local antes y después del cambio, la configuración vacía y los límites del bloqueo.

ESLint y la compilación de TypeScript y Vite pasaron. Las 48 pruebas existentes de Playwright pasaron en Chromium. Se hicieron además ocho ensayos temporales de aceptación y rechazo con un servicio simulado. No se añadieron dependencias. No se ejecutó CI remota ni se probó en dispositivos físicos. Se revisaron las capturas del aviso de prueba en móvil y escritorio sin repetir el verificador de diseño del Sprint 4.

## Cierre técnico local · 13 de diciembre de 2026

Las ocho tareas del Sprint 5 están verificadas localmente. Quedan por separado las pruebas permanentes del reloj y la galería señaladas en S3 y S4.

| Tarea | Resultado |
|---|---|
| T6 | [Preferencias](../Frontend/src/services/useConsent.ts) con persistencia condicional, rechazo, retirada y bloqueo ante errores. El servicio simulado se detuvo al retirar el permiso y no volvió a iniciarse al recargar. |
| T7 | [Tres borradores](../Frontend/src/data/legal.ts) accesibles desde el pie mediante ?documento=privacidad, ?documento=cookies y ?documento=terminos. Cada página tiene título propio, aviso de revisión profesional y enlace de retorno. |
| T8 | [Pruebas de privacidad](../Frontend/tests/privacidad.spec.ts) y [documentos](../Frontend/tests/legal.spec.ts) integradas en el comando de Playwright que ejecuta CI. Sin nuevas dependencias. |

La primera comprobación en móvil reveló que al regresar a #pie el navegador buscaba el destino antes de que React lo montara. Se corrigió el foco y desplazamiento inicial tras el montaje. Se repitió el recorrido en las tres páginas y se añadió la prueba de regresión.

- Frontend en Windows con Node 26.13.1. ESLint, TypeScript y Vite correctos. Playwright ejecutó 72 de 72 pruebas en Chromium con tres trabajadores a 320, 390, 768 y 1440 px. Se verificó teclado, retorno, recarga, bloqueo de almacenamiento, datos corruptos, alcance distinto y ausencia de contactos externos en la prueba de producción. Aviso de consola por NO_COLOR y FORCE_COLOR sin impacto en el resultado.
- .NET 10.0.404. Compilación Release con --no-restore sin errores ni advertencias. Test-ApiHealth.ps1 en el puerto 5087 devolvió HTTP 200 y status ok. No hubo cambios en Backend.
- El flujo de GitHub Actions ya invoca npm run test:e2e. Se revisó el YAML sin lanzar el flujo remoto. No se verificaron dispositivos físicos, infraestructura de producción ni cumplimiento legal definitivo.

Para la demostración de S6 mantener la configuración vacía. Revisar los borradores con Daniel y un profesional antes de cualquier publicación comercial. Quedan pendientes identidad legal definitiva, canal para solicitudes y datos del alojamiento. La referencia para las consultas sobre datos personales es la [Ley 1581 de 2012, artículo 8](https://www.funcionpublica.gov.co/eva/gestornormativo/norma.php?i=49981).

## Límites y planificación

No se autorizan Google Analytics ni Meta Pixel. El formulario queda fuera del MVP. Las estadísticas agregadas requieren evaluar implementación, mantenimiento, recursos, conservación y privacidad antes de decidir. No hay autorización para activarlas.

Para S7–S10 se propone separar la identidad de cada hito de su orden y su fotografía. El editor permitiría crear, editar y reorganizar hitos, sustituir fotos sin perderlos, modificar la visión y actualizar u ocultar canales. Reutilizar borrador, vista previa, revisión y publicación. Estimar el impacto y pedir aprobación antes de ampliar significativamente el presupuesto. Este sprint no implementa el panel.
