#Requires -Version 7.0
param([string] $TlsDirectory)

$ErrorActionPreference = 'Stop'
if (!$IsWindows) { throw 'Este script requiere Windows y PowerShell 7.' }

$backend = Join-Path $PSScriptRoot 'Backend'
$frontend = Join-Path $PSScriptRoot 'Frontend'
$apiUrl = 'http://127.0.0.1:5080'
$webUrl = 'http://127.0.0.1:5173'
if ($PSBoundParameters.ContainsKey('TlsDirectory')) {
    if ([string]::IsNullOrWhiteSpace($TlsDirectory)) { throw 'Indica el directorio TLS.' }
    $TlsDirectory = (Resolve-Path -LiteralPath $TlsDirectory).ProviderPath
    $relative = [IO.Path]::GetRelativePath($PSScriptRoot, $TlsDirectory)
    if (!$relative.StartsWith('..\') -and ![IO.Path]::IsPathRooted($relative)) {
        throw 'Mantén los archivos TLS fuera del repositorio.'
    }
    foreach ($file in 'localhost.crt', 'localhost.key', 'ca.crt') {
        if (!(Test-Path -LiteralPath (Join-Path $TlsDirectory $file) -PathType Leaf)) {
            throw "Falta $file en el directorio TLS."
        }
    }
    $apiUrl = 'https://127.0.0.1:5444'
    $webUrl = 'https://127.0.0.1:5443'
}

foreach ($tool in 'dotnet.exe', 'node.exe', 'npm.cmd') {
    if (!(Get-Command $tool -CommandType Application -ErrorAction SilentlyContinue)) {
        throw "Falta $tool en PATH. Consulta el README antes de iniciar."
    }
}
if (!(dotnet.exe --list-sdks | Select-String '^10\.')) { throw 'Se requiere el SDK de .NET 10.' }
if (!(Test-Path -LiteralPath "$backend/obj/project.assets.json" -PathType Leaf)) {
    throw 'Falta restaurar Backend. Consulta el README.'
}
if (!(Test-Path -LiteralPath "$frontend/node_modules/.bin/vite.cmd" -PathType Leaf)) {
    throw 'Faltan las dependencias del frontend. Consulta el README.'
}

foreach ($url in $apiUrl, $webUrl) {
    $listener = [Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback, ([uri]$url).Port)
    try {
        $listener.ExclusiveAddressUse = $true
        $listener.Start()
    } catch {
        throw "No se puede usar $url. Comprueba si el puerto está ocupado."
    } finally {
        $listener.Stop()
    }
}

if (!('BwlDevJob' -as [type])) {
    Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

public static class BwlDevJob
{
    [DllImport("kernel32.dll", EntryPoint = "CreateJobObjectW", SetLastError = true)]
    public static extern SafeFileHandle Create(IntPtr attributes, IntPtr name);
    [DllImport("kernel32.dll", SetLastError = true)]
    public static extern bool AssignProcessToJobObject(SafeFileHandle job, IntPtr process);
    [DllImport("kernel32.dll", SetLastError = true)]
    public static extern bool TerminateJobObject(SafeFileHandle job, uint exitCode);
}
'@
}

$job = [BwlDevJob]::Create([IntPtr]::Zero, [IntPtr]::Zero)
if ($job.IsInvalid) { throw 'Windows no pudo crear el grupo de procesos.' }
$processes = [Collections.Generic.List[Diagnostics.Process]]::new()

function Start-BwlDevProcess($directory, $command, $arguments) {
    $options = [Diagnostics.ProcessStartInfo]::new($command, $arguments)
    $options.WorkingDirectory = $directory
    $options.UseShellExecute = $false
    $options.Environment['DOTNET_GENERATE_ASPNET_CERTIFICATE'] = 'false'
    $options.Environment['DOTNET_WATCH_SUPPRESS_LAUNCH_BROWSER'] = '1'
    $options.Environment['DOTNET_WATCH_SUPPRESS_BROWSER_REFRESH'] = '1'
    $options.Environment.Remove('BWL_DEV_TLS') | Out-Null
    if ($TlsDirectory) {
        if ($directory -eq $backend) {
            $options.Environment['Kestrel__Certificates__Default__Path'] = Join-Path $TlsDirectory 'localhost.crt'
            $options.Environment['Kestrel__Certificates__Default__KeyPath'] = Join-Path $TlsDirectory 'localhost.key'
            if (!$env:DOTNET_ENVIRONMENT -and !$env:ASPNETCORE_ENVIRONMENT) {
                $options.Environment['DOTNET_ENVIRONMENT'] = 'Development'
            }
        } else {
            $options.Environment['BWL_DEV_TLS'] = $TlsDirectory
            $options.Environment['NODE_EXTRA_CA_CERTS'] = Join-Path $TlsDirectory 'ca.crt'
        }
    }
    $process = [Diagnostics.Process]::Start($options)
    $processes.Add($process)
    if (![BwlDevJob]::AssignProcessToJobObject($job, $process.Handle)) {
        if (!$process.HasExited) { $process.Kill($true) }
        throw "No se pudo supervisar $command."
    }
}

try {
    Write-Host "API       $apiUrl/api/health"
    Write-Host "Frontend  $webUrl/"
    Write-Host 'Pulsa Ctrl+C para detener ambos servidores.'
    Start-BwlDevProcess $backend 'dotnet.exe' "watch --no-restore --no-launch-profile --non-interactive -- --urls $apiUrl"
    Start-BwlDevProcess $frontend $env:ComSpec '/d /c npm.cmd run dev -- --clearScreen false'
    while ($true) {
        foreach ($process in $processes) {
            if ($process.HasExited) { throw "Un servidor terminó con código $($process.ExitCode)." }
        }
        Start-Sleep -Milliseconds 300
    }
} finally {
    foreach ($process in $processes) { [void]$process.WaitForExit(1000) }
    [void][BwlDevJob]::TerminateJobObject($job, 1)
    $job.Dispose()
    foreach ($process in $processes) { $process.Dispose() }
}
