# BakedWithLove

Web en desarrollo para consultar la carta de un café-restaurante según el momento del día.

En el [Sprint 3](docs/SPRINT-03.md), Nuestra carta permite consultar 13 productos preliminares. La selección automática sigue la hora de Colombia. Puedes elegir otra franja, consultar toda la carta o reactivar Seguir horario. Al cerrar se muestra el aviso del establecimiento. Los precios, fotos y categorías definitivas están pendientes. La API expone `GET /api/health`. La carta funciona con datos locales.

La [galería del Sprint 4](docs/SPRINT-04.md) muestra cuatro fotografías de referencia. En Galería puedes filtrar por categoría y abrir una foto. Usa las flechas para pasar a otra, 2× para ampliar y Escape para cerrar.

El [Sprint 5](docs/SPRINT-05.md) incorpora Nuestra historia y Contacto. La trayectoria de 2021 a 2026 tiene espacios reservados para el archivo familiar. La visión 2030 recoge aspiraciones. La ubicación es provisional y los canales siguen sin enlaces hasta recibir los datos oficiales.

El [aviso de consentimiento](docs/PRIVACIDAD-TECNICA.md) permanece oculto porque no hay servicios opcionales configurados. Si los hubiera, se podrá aceptar, rechazar y modificar la preferencia desde el pie. Los tres documentos legales del pie son borradores pendientes de revisión profesional. El [roadmap](docs/ROADMAP.md) incluye la [demo visual del Sprint 6](docs/DEMO-VISUAL.md) y prevé acceso de pruebas en el Sprint 12.

## Puesta en marcha en Windows

Usa PowerShell 7, Node.js 26 con npm y el SDK de .NET 10. El entorno validado tiene PowerShell 7.6.9, Node 26.13.1, npm 11.20.0 y SDK 10.0.404. La primera instalación necesita acceso a internet.

Con las dependencias preparadas, ejecuta `./dev.ps1` en PowerShell 7 desde la raíz o invoca el script por su ruta desde otra carpeta. Inicia [Vite](http://127.0.0.1:5173/) y la [API](http://127.0.0.1:5080/api/health) con recarga automática. Ctrl+C detiene ambos. Si un puerto está ocupado, el script se detiene sin cerrar el proceso que lo usa.

Para la primera instalación ejecuta `dotnet restore Backend` y `npm.cmd --prefix Frontend ci` desde la raíz. El script conserva el arranque HTTP local, sin perfil de lanzamiento. No aprovisiona Data Protection ni prepara la base. Consulta la [configuración de claves](docs/ARQUITECTURA.md#arq-04--claves-de-aspnet-core-data-protection) si necesitas protección privada.

### HTTPS local opcional

Para probar autenticación, usa `.\dev.ps1 -TlsDirectory 'C:\ruta\externa\tls'` con un directorio privado existente fuera del repositorio. Debe contener `localhost.crt` válido para la IP 127.0.0.1, `localhost.key` y la autoridad pública `ca.crt`, en formato PEM. El navegador debe confiar en esa autoridad. El script no genera ni instala certificados. Usa un perfil de pruebas aislado y conserva la validación TLS.

Abre únicamente [Vite por HTTPS](https://127.0.0.1:5443/). Las solicitudes relativas a `/api/auth` pasan por Vite hacia Kestrel en 5444. Se necesitan un anillo independiente ya inicializado, su referencia de confianza y una base de pruebas migrada con un usuario sintético. Consulta el [flujo de prueba](docs/ARQUITECTURA.md#t07-d2--https-local-y-flujo-de-autenticación). El acceso administrativo todavía está en desarrollo.

Si prefieres iniciar cada servidor por separado, abre dos terminales en la raíz del repositorio.

### 1. Frontend

```powershell
Set-Location .\Frontend
npm.cmd ci
npm.cmd run dev
```

Abre [Inicio](http://127.0.0.1:5173/). En los arranques siguientes puedes omitir `npm.cmd ci` si no cambió el archivo de bloqueo.

### 2. API

```powershell
dotnet run --project .\Backend --no-launch-profile --urls http://127.0.0.1:5080
```

Comprueba la [API directa](http://127.0.0.1:5080/api/health) y el [proxy de Vite](http://127.0.0.1:5173/api/health). Ambos deben responder con HTTP 200 y `{"status":"ok"}`.

La [disponibilidad interna](http://127.0.0.1:5080/api/ready) devuelve 503 hasta [preparar la base](docs/ARQUITECTURA.md#preparar-la-base-de-desarrollo). Con el esquema migrado y el almacenamiento configurado accesible devuelve 200. La demo local sigue funcionando sin base.

Detén cada servidor con Ctrl+C antes de ejecutar las comprobaciones.

## Pruebas locales

Desde la raíz, instala las dependencias con `npm.cmd --prefix Frontend ci` si todavía no lo hiciste.

### Interfaz

```powershell
Set-Location .\Frontend
npm.cmd run lint
npm.cmd run test:unit
npm.cmd run build
npx.cmd playwright install chromium --only-shell
npm.cmd run test:e2e
Set-Location ..
```

Vitest comprueba los horarios y el catálogo sin navegador. Playwright inicia la vista previa del último build en 4173 y un servidor de ensayo en 5186 para simular servicios opcionales y franjas vacías. Deja ambos puertos libres y vuelve a compilar después de modificar la interfaz. Repite la instalación del navegador al actualizar Playwright. La suite comprueba anchos de 320, 390, 768 y 1440 px, enlaces, teclado, movimiento reducido, preferencias y borradores legales.

### Backend

Las [pruebas de migraciones](Backend.Tests/Data/MigrationTests.cs) usan archivos temporales. Para preparar una base persistente consulta el [procedimiento de desarrollo](docs/ARQUITECTURA.md#preparar-la-base-de-desarrollo).

```powershell
dotnet restore Backend.Tests
dotnet build Backend.Tests --configuration Release --no-restore
dotnet test Backend.Tests --configuration Release --no-build
pwsh -NoProfile -File ./scripts/Test-ApiHealth.ps1
```

Backend.Tests referencia y compila la API. xUnit usa datos sintéticos, SQLite temporal, procesos locales y Kestrel HTTPS. La suite completa de T07 se ha verificado en Windows. El script de salud inicia su propio proceso en el puerto 5080, valida el estado HTTP y el JSON y lo detiene. Si el puerto está ocupado, añade `-Port 5081` al último comando.

El arranque HTTP no migra la base ni da de alta administradores. La autenticación privada requiere HTTPS, la base migrada y el anillo de [Data Protection](docs/ARQUITECTURA.md). Consultar el [alta inicial](docs/ARQUITECTURA.md#alta-inicial-por-consola-privada--t07-g1) y la [recuperación local](docs/ARQUITECTURA.md#procedimiento-local-de-t07-g3) antes de cualquier intervención autorizada. La disponibilidad pública y las sondas no acreditan acceso administrativo.

## Estructura y herramientas

| Ruta | Responsabilidad |
|---|---|
| [Frontend/src](Frontend/src/) | React 19, TypeScript, estilos CSS y componentes de Inicio. Vite sirve y compila la aplicación. |
| [Frontend/tests](Frontend/tests/) | Pruebas unitarias en tests/unit con Vitest y recorridos de Playwright con Chromium. |
| [Backend](Backend/) | Minimal API en C# con ASP.NET Core 10. |
| [Backend.Tests](Backend.Tests/) | Pruebas xUnit de dominio, persistencia, migraciones, disponibilidad y seguridad administrativa. |
| [scripts](scripts/) | Comprobación HTTP en PowerShell. |
| [docs](docs/) | Decisiones, planificación y resultados por sprint. |

El [flujo de GitHub Actions](.github/workflows/ci.yml) se ejecuta en PR hacia `main` y grupos de integración. Conserva frontend y Playwright, compilación Release de la API y health en Ubuntu. Añade `Backend.Tests (Windows)` para compilar y ejecutar xUnit con DPAPI y permisos de Windows. Pendientes la ejecución remota de S7 y la comprobación de los controles obligatorios de la rama.

## Documentación

- [Arquitectura y entorno local](docs/ARQUITECTURA.md)
- [Sprint 7 e inventario comercial](docs/SPRINT-07.md), [contratos de la Minimal API](docs/API-CONTRACTS.md) y [diseño de datos aprobado](docs/MODELO-DATOS.md)
- [Sistema de diseño](docs/DESIGN.md)
- [Requisitos y propuesta para gestionar la carta](docs/GESTION-CARTA.md)
- [Plan de 16 sprints](docs/ROADMAP.md)
- [Sprint 1](docs/SPRINT-01.md) y [Sprint 2](docs/SPRINT-02.md)
- [Validaciones y limitaciones](docs/VALIDACION.md)
- [Auditoría y pruebas del Sprint 6](docs/SPRINT-06.md) y [deuda técnica](docs/DEUDA-TECNICA.md)
