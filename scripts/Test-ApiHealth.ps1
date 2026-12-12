#Requires -Version 7.0
[CmdletBinding()]
param(
    [ValidateRange(1024, 65535)]
    [int] $Port = 5080
)

$ErrorActionPreference = 'Stop'
$assembly = Join-Path $PSScriptRoot '../Backend/bin/Release/net10.0/BakedWithLove.Api.dll'
if (!(Test-Path -LiteralPath $assembly)) {
    throw 'Compila Backend en Release antes de ejecutar la prueba.'
}

$baseUrl = "http://127.0.0.1:$Port"
$listener = [Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback, $Port)
try {
    $listener.Start()
} finally {
    $listener.Stop()
}

$options = [Diagnostics.ProcessStartInfo]::new('dotnet')
$options.UseShellExecute = $false
$options.CreateNoWindow = $true
$options.ArgumentList.Add($assembly)
$options.ArgumentList.Add('--urls')
$options.ArgumentList.Add($baseUrl)

$api = [Diagnostics.Process]::Start($options)
try {
    $deadline = [datetime]::UtcNow.AddSeconds(30)
    while ($true) {
        if ($api.HasExited) {
            throw "La API terminó antes de responder. Código $($api.ExitCode)."
        }

        try {
            $response = Invoke-WebRequest "$baseUrl/api/health" -TimeoutSec 3 -NoProxy -SkipHttpErrorCheck -MaximumRedirection 0
            break
        } catch [System.Net.Http.HttpRequestException] {
            if ([datetime]::UtcNow -ge $deadline) { throw }
            Start-Sleep -Milliseconds 300
        }
    }

    if ($response.StatusCode -ne 200 -or $response.Headers['Content-Type'][0] -notmatch '^application/json(;|$)') {
        throw "Se esperaba HTTP 200 con JSON. Respuesta HTTP $($response.StatusCode)."
    }

    $body = ConvertFrom-Json -InputObject $response.Content -AsHashtable -NoEnumerate
    if ($body -isnot [System.Collections.IDictionary] -or $body['status'] -isnot [string] -or $body['status'] -cne 'ok') {
        throw 'La respuesta debe ser un objeto JSON con status igual a ok.'
    }

    Write-Output "GET /api/health OK (HTTP 200, status ok)"
} finally {
    if (!$api.HasExited) {
        $api.Kill()
        $api.WaitForExit()
    }
    $api.Dispose()
}
