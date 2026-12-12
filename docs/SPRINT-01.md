# Sprint 1 · Base local

El objetivo es arrancar las dos aplicaciones y validar la dirección visual antes de construir la carta.

| Tarea y alcance | Requiere | Aceptación |
|---|---|---|
| 1. Separar aplicaciones y documentación | Inspección | Tres carpetas y exclusiones de artefactos |
| 2. Planificar trabajo | 1 | 16 grupos de ocho tareas con hitos 6 y 12 |
| 3. Decidir diseño editorial | 2 | Dos skills aplicadas, contraste medido, tipos, espacios y movimiento definidos |
| 4. Configurar cliente TSX | 3 | Lockfile, instalación limpia, build y lint |
| 5. Comprobar disponibilidad de la API | 4 | Build y GET /api/health con 200 y status ok |
| 6. Aplicar estilos a una muestra estática | 5 | Variables, foco, adaptación sin desborde y movimiento reducido comprobados |
| 7. Conectar servidores y explicar ejecución | 6 | Misma respuesta por el proxy y por la API, guía Windows |
| 8. Cerrar el sprint | 7 | Repetir validaciones, inventariar archivos y registrar límites |

## Cierre del 12 de diciembre de 2026

| Tarea | Resultado y evidencia |
|---|---|
| 1 | Completa. Frontend, Backend y docs comprobados con Get-Item. Revisado .gitignore. |
| 2 | Completa. Recuento por encabezado en [ROADMAP](ROADMAP.md) de 16 grupos de 8. Hitos en 6 y 12. |
| 3 | Completa. [Diseño](DESIGN.md) con dos consultas de sistema, una de React y selección place/cafe. Contrastes de 15,71 y 5,33 a 1. |
| 4 | Completa. npm ci instaló 116 paquetes y la auditoría informó cero vulnerabilidades. TypeScript, Vite y ESLint sin errores. |
| 5 | Completa. SDK 10.0.404 en Release, cero errores y advertencias. HTTP 200 con status ok. |
| 6 | Completa para la muestra. Seis anchos y dos preferencias de movimiento, foco y consola comprobados en Chrome con Playwright del entorno. [Revisión detallada](VALIDACION.md). |
| 7 | Completa. La raíz de Vite respondió 200. Salud directa y por proxy dieron 200 con el mismo cuerpo. [Guía Windows](ARQUITECTURA.md). |
| 8 | Completa. Segunda ejecución correcta de lint, build del cliente, build Release sin restaurar y pruebas HTTP. Servidores detenidos. |

## Inventario

- Raíz nueva de configuración local en .gitignore. Sin repositorio Git inicializado. AGENTS.md, skills-lock.json y las skills permanecen intactos.
- Frontend incluye package.json, package-lock.json, tsconfig.json, eslint.config.js, vite.config.ts, index.html, src/main.tsx, src/App.tsx, src/styles/base.css y src/styles/tokens.css.
- Backend incluye BakedWithLove.Api.csproj y Program.cs.
- docs incluye ROADMAP.md, DESIGN.md, ARQUITECTURA.md, SPRINT-01.md y VALIDACION.md.
- Generados locales excluidos en .gitignore bajo node_modules, dist, bin, obj y .taste-skill (perfiles, capturas e informes).

## Incidencias y límites

Python ausente del PATH. Se usó el intérprete local 3.12.14. El aislamiento bloqueó npm y NuGet. Las operaciones funcionaron con acceso autorizado. Se corrigió el 404 del favicon con un icono vacío hasta disponer de marca. La última prueba registró cero errores de consola.

El primer check.mjs agotó el tiempo y el segundo falló al recorrer sections. Se comprobó el render con Playwright por separado. copy-lint leyó cero palabras del HTML sin montar, por lo que se revisó el TSX directamente. No se ejecutaron perf.mjs, pruebas en teléfonos físicos ni una suite unitaria. No hay lógica comercial todavía.

### GATE: DONE (Detente al finalizar la Tarea 8)

gate: build closed at the user's word, after round 1 of 3; 15 FAILs were open at the last run (in .taste-skill/gate.json). Every later stop is allowed.

El verificador de página comercial terminó con 15 hallazgos abiertos y sin exenciones. El cierre por alcance no equivale a aprobación visual de la web pública.

- cta, copy-headline, copy-fact y moment-none piden acción principal, categoría en el título, dato concreto y una composición de portada. La muestra solo prueba la identidad.
- run-on interpreta Love como otra oración. Se conserva la grafía del nombre entregado.
- hero-screen (3), section-height y one-section esperan una portada y un pie en pantallas separadas.
- container-edges (4) y container esperan la estructura de contenedores del kit en cabecera, raíz, contenido y pie.
- Tres advertencias afectan al titular, metadatos para compartir y altura de sección.

La base permite iniciar el Sprint 2 tras autorización. Revisar entonces la jerarquía y los destinos reales. Siguen por confirmar los límites de las franjas, los productos, las imágenes, los hitos de 2021 a 2026, la visión 2030 y los textos legales. No hay despliegue ni acceso del cliente.
