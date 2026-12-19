## Evaluación técnica previa

- Máximo ~60 líneas en el chat. Sin diagramas ni tablas de más de 5 filas.
- Orden: dictamen (2 líneas) → decisiones que necesito de ti → riesgos nuevos → subtareas propuestas.
- Alternativas: máximo 3 viñetas de pro/contra cada una y una recomendación.
- Matriz de pruebas, archivos afectados y riesgos con ID van a docs/SPRINT-XX.md; en el chat solo el enlace y el conteo.
- Si algo ya está en docs/, referenciarlo, no repetirlo.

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

## 10. Comandos de referencia (PowerShell 7)

Ejecutar desde la raíz del repositorio, salvo que se indique lo contrario.

### Backend (.NET 10)

dotnet restore
dotnet build --no-restore
dotnet test --no-build
dotnet test --filter "FullyQualifiedName~<NombreDelTest>"
dotnet run --project <src/BakedWithLove.Api>

### Frontend (React + Vite)

Ejecutar desde <frontend/>:

npm run dev
npm run build
npm run lint
npm run test            # Vitest
npx playwright test     # E2E

### Migraciones (EF Core)

Crear una migración requiere autorización. Aplicarla sobre una base real, también.

dotnet ef migrations add <Nombre> --project <src/...Infrastructure> --startup-project <src/...Api>

### Notas de PowerShell 7

- `&&` y `||` funcionan; en Windows PowerShell 5.1 no. Asumir siempre `pwsh`.
- Variables de entorno: `$env:NOMBRE = "valor"` (no `export`).
- Usar comillas en rutas con espacios y preferir rutas relativas.
- No usar comandos de bash (`rm -rf`, `cat`, `grep`) sin verificar su equivalente.

## 11. Estructura del repositorio

<src/>        Backend (API, dominio, infraestructura)
<tests/>      Pruebas xUnit
<frontend/>   React + TypeScript + Vite
<e2e/>        Pruebas Playwright (si están separadas)
docs/         Documentación (ver sección 4)

Mantener este mapa actualizado solo cuando cambie la estructura de carpetas, no con cada sprint.

## 12. Convenciones de código

- Idioma del código (clases, métodos, variables): <inglés / español>.
- Idioma de comentarios y documentación: español.
- C#: nullable habilitado, `async/await` de punta a punta, sin `.Result` ni `.Wait()`.
- C#: inyección de dependencias nativa; no añadir contenedores de terceros.
- TypeScript: modo `strict`, sin `any` salvo justificación documentada.
- Seguir el formateo existente (`.editorconfig` / ESLint / Prettier) y no reformatear archivos que no se tocan.
- Nombres de migraciones: descriptivos en PascalCase (`AddMenuItemPrice`).
- Un cambio, un propósito: evitar refactors paralelos fuera del alcance autorizado.

## 13. Seguridad y secretos

- Los secretos nunca van en el repositorio ni en archivos versionados.
- En desarrollo local usar `dotnet user-secrets` o variables de entorno.
- Si falta un secreto necesario, detenerse e informar; no inventar valores ni usar placeholders que parezcan reales.
- Fail closed, ejemplos concretos:
  - Si falla la validación antiforgery, rechazar la petición.
  - Si el usuario no está autenticado o no tiene el rol, devolver 401/403, nunca degradar a modo público.
  - Si falta una configuración de seguridad, la aplicación no debe arrancar en silencio con valores inseguros.
- No registrar en logs contraseñas, tokens, cookies ni datos personales.

## 14. Ante dudas o bloqueos

- Ante ambigüedad en el alcance, preguntar antes de asumir.
- Si una validación falla, informar el fallo tal cual; no ajustar el test ni la configuración para que pase.
- Si el trabajo requiere salirse del alcance autorizado, detenerse y proponerlo como tarea aparte.
- Si algo del entorno no se puede verificar (CI, base real, certificados), declararlo como "pendiente", nunca como "superado".

## 15. Plantilla de informe

### Resumen
<una o dos líneas>

### Trabajo realizado
- ...

### Archivos afectados
- ...

### Validación
| Tipo | Comando / método | Resultado |
|---|---|---|
| Estática | | |
| Pruebas locales | | |
| Integración real | | |
| CI remota | | pendiente / ok |

### Riesgos y pendientes
- ...

### Limitaciones (no ejecutado)
- ...

### Estado final
<Completada / Parcial / Bloqueada>. Detenido a la espera de instrucciones.