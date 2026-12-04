<#
.SYNOPSIS
Espera que el middleware responda en /api/status y muestra el estado (lo usan la instalación y la actualización).

.EXAMPLE
.\Wait-LabMiddleware.ps1 -WebPort 8080
#>
param(
    [int] $WebPort = 8080,
    [int] $TimeoutSeconds = 90
)

$ErrorActionPreference = 'Stop'

$url = "http://localhost:$WebPort/api/status"
$deadline = (Get-Date).AddSeconds($TimeoutSeconds)
while ((Get-Date) -lt $deadline) {
    try {
        $status = Invoke-RestMethod -Uri $url -TimeoutSec 5
        Write-Host "El middleware responde en $url"
        $status | Format-List
        return
    }
    catch {
        Start-Sleep -Seconds 3
    }
}

throw "El middleware no respondió en $url en $TimeoutSeconds s. Mirá el Visor de eventos (registro Aplicación, origen LabMiddleware) y el estado del servicio."
