# Arranque local en Windows

Entorno comprobado con Node 26.13.1, npm 11.20.0 y SDK .NET 10.0.404. Abrir dos terminales PowerShell en la raíz de Delivery.

## Terminal 1 · API

```powershell
dotnet run --project .\Backend --no-launch-profile --urls http://127.0.0.1:5080
```

## Terminal 2 · React

```powershell
Set-Location .\Frontend
npm.cmd ci
npm.cmd run dev
```

Abrir [Inicio](http://127.0.0.1:5173/). Comparar [salud directa](http://127.0.0.1:5080/api/health) y [salud por Vite](http://127.0.0.1:5173/api/health). Ambas deben devolver HTTP 200 y `{"status":"ok"}`. Detener cada proceso con Ctrl+C. Repetir npm ci en una instalación nueva o si cambia el lockfile.

## Flujo y límites

- Vite sirve index.html. main.tsx monta App en modo estricto. Inicio funciona sin API. El navegador solo solicita recursos locales.
- App compone SiteHeader, main con Introduction y SiteFooter. Los tres componentes viven en Frontend/src/components. La navegación usa anclas HTML y destinos con tabIndex negativo para aceptar el foco sin agregar paradas a Tab. La marca apunta a #inicio, el salto a #contenido y el retorno a #cabecera.
- Vite reenvía /api a Kestrel en desarrollo. Esto permite probar el contrato desde el mismo origen sin abrir CORS. Reservar 5173 y 5080 en la máquina. El proxy de producción queda pendiente.
- Program.cs expone una comprobación del proceso con Minimal API. El SDK Web incluye ASP.NET Core. Aún no hay persistencia ni datos comerciales.
- React y React DOM renderizan TSX. El plugin de React integra la recarga en desarrollo. TypeScript y los tipos de React verifican el código. ESLint, @eslint/js y typescript-eslint aplican reglas recomendadas. Fontsource sirve Nunito latina sin contactar a Google. El lockfile fija el árbol instalado.
- tokens.css concentra los valores de [diseño](DESIGN.md). base.css aplica composición, foco y movimiento. El [consentimiento](PRIVACIDAD-TECNICA.md) solo usa localStorage cuando hay servicios opcionales configurados. La lista está vacía.
- main.tsx selecciona LegalPage para los tres valores conocidos del parámetro documento. Estas páginas no montan la carta ni activan servicios. Las demás URL muestran App con sus cinco destinos. El retorno a #pie se resuelve tras montar React.

## Pruebas en navegador

El segundo servidor de Playwright usa Vite en 5186 para sustituir en memoria servicios opcionales o datos de carta durante los ensayos de consentimiento y franja vacía. La compilación pública no incluye esas simulaciones. Las reglas comerciales se prueban aparte con Vitest en Node mediante npm.cmd run test:unit.

La [suite de Inicio](../Frontend/tests/inicio.spec.ts) usa @playwright/test como dependencia de desarrollo. Ejecuta el build de producción con Vite Preview en el puerto 4173. Playwright inicia y detiene el servidor. El cliente compilado no incluye el navegador ni el código de pruebas. Consultar el [README](../README.md#pruebas-locales) para instalar Chromium y ejecutar las mismas comprobaciones en Windows.

## Controles desde la raíz

```powershell
npm.cmd --prefix Frontend run lint
npm.cmd --prefix Frontend run build
dotnet build Backend -c Release
```

Para probar el proxy con los servidores activos, ejecutar en otra terminal.

```powershell
foreach ($port in 5080, 5173) {
    $r = Invoke-WebRequest "http://127.0.0.1:$port/api/health" -UseBasicParsing
    if ($r.StatusCode -ne 200 -or ($r.Content | ConvertFrom-Json).status -ne 'ok') {
        throw "Falló la comprobación en $port"
    }
}
```
