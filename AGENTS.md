# BakedWithLove — Guía de trabajo para agentes

## 1. Contexto del proyecto

BakedWithLove es una plataforma web editorial para una cafetería-restaurante. Incluye una página pública y un panel administrativo protegido.

El proyecto se desarrolla mediante sprints, tareas y subtareas con autorización explícita del Tech Lead.

## 2. Stack tecnológico

- Backend: C#, .NET 10 y ASP.NET Core Minimal API.
- Persistencia: EF Core y SQLite.
- Seguridad: ASP.NET Core Identity, cookies, Data Protection y antiforgery.
- Frontend: React, TypeScript, Vite y CSS.
- Pruebas: xUnit, Vitest y Playwright.
- Entorno local: Windows y PowerShell 7.
- Control de versiones: Git, GitHub y GitHub Actions.

## 3. Metodología de trabajo

Seguir estrictamente este ciclo:

1. Evaluación técnica previa.
2. Identificación de riesgos y dependencias.
3. Propuesta de implementación.
4. Esperar autorización explícita.
5. Implementar únicamente el alcance autorizado.
6. Ejecutar las validaciones correspondientes.
7. Documentar resultados y limitaciones.
8. Presentar informe y detener la ejecución.

No iniciar automáticamente la siguiente tarea.

Una evaluación técnica no constituye autorización para modificar archivos.

## 4. Lectura selectiva de documentación

Evitar leer toda la documentación o recorrer el repositorio completo de manera indiscriminada.

Consultar primero el estado de Git, la tarea autorizada y las secciones relevantes del documento del sprint correspondiente.

Utilizar los siguientes documentos según la naturaleza de la tarea:

| Documento | Cuándo consultar |
|---|---|
| docs/ROADMAP.md | Planificación, alcance y dependencias entre sprints |
| docs/ARQUITECTURA.md | Arquitectura, infraestructura y seguridad |
| docs/MODELO-DATOS.md | Entidades, persistencia y migraciones |
| docs/API-CONTRACTS.md | Comportamiento y contratos HTTP |
| docs/API-DTO.md | Solicitudes y respuestas de la API |
| docs/DESIGN.md | Diseño visual e interfaces |
| docs/VALIDACION.md | Criterios y procedimientos de validación |
| docs/SPRINT-XX.md | Tareas, autorizaciones, riesgos y evidencias del sprint |

Buscar primero encabezados, identificadores y secciones relevantes antes de cargar documentos completos.

Ampliar la lectura cuando existan dependencias, contradicciones, incertidumbre técnica o riesgos de seguridad.

No repetir investigaciones sobre decisiones previamente aprobadas sin una justificación técnica.

## 5. Principios arquitectónicos

- Mantener el monolito modular.
- Respetar las decisiones arquitectónicas documentadas.
- Priorizar las capacidades nativas del framework.
- Evitar abstracciones, dependencias y complejidad innecesarias.
- Mantener separadas las responsabilidades públicas y administrativas.
- Aplicar fail closed en operaciones sensibles.
- No debilitar controles de seguridad para facilitar el desarrollo local.

Si el código y la documentación presentan contradicciones relevantes, informar antes de continuar.

## 6. Restricciones operativas

Sin autorización explícita, no:

- Realizar commits, push, merge o cambios de rama.
- Eliminar o modificar stashes existentes.
- Instalar dependencias adicionales.
- Aplicar migraciones sobre bases de datos reales.
- Aprovisionar usuarios, secretos, claves o certificados reales.
- Modificar la confianza de certificados del sistema operativo.
- Cambiar contratos públicos o decisiones arquitectónicas.
- Implementar tareas futuras.
- Eliminar, desactivar o debilitar pruebas para obtener resultados satisfactorios.

Preservar los cambios existentes del usuario.

## 7. Validación

Ejecutar pruebas proporcionales al alcance autorizado.

En cierres de tareas principales, ejecutar la regresión completa cuando corresponda.

Distinguir expresamente entre:

- Validación estática.
- Pruebas automatizadas locales.
- Pruebas de integración real.
- Validaciones simuladas.
- CI remota.
- Validaciones operativas pendientes.

No declarar superada una comprobación que no se haya ejecutado.

No utilizar el número de pruebas como sustituto de su calidad.

## 8. Informes técnicos

Presentar informes concisos que incluyan:

- Trabajo realizado.
- Archivos afectados.
- Resultados de validación.
- Riesgos nuevos o pendientes.
- Limitaciones y comprobaciones no ejecutadas.
- Estado final de la tarea.

Evitar repetir extensamente información ya documentada.

Registrar las evidencias detalladas en el documento correspondiente del sprint.

## 9. Continuidad y eficiencia

Al iniciar una sesión nueva, reconstruir únicamente el contexto necesario para la tarea actual.

No asumir avances que no estén respaldados por el código, Git o la documentación.

Consultar las decisiones aprobadas antes de proponer alternativas.

Mantener AGENTS.md como guía estable. Los avances, conteos de pruebas, commits y riesgos específicos pertenecen a los documentos del sprint.