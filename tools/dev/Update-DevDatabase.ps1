<#
.SYNOPSIS
Aplica las migraciones pendientes a la base de desarrollo, con el rol dueño (lab_owner).

.DESCRIPTION
Lee la cadena de conexión de database.local.json (en la raíz del repositorio, fuera de git; ver CLAUDE.md).
El servicio nunca aplica migraciones: se conecta con lab_app, que no puede cambiar el esquema.
#>
$ErrorActionPreference = 'Stop'

$repositoryRoot = Resolve-Path (Join-Path $PSScriptRoot '..\..')
$configPath = Join-Path $repositoryRoot 'database.local.json'
if (-not (Test-Path $configPath)) {
    throw "No existe $configPath. Ver CLAUDE.md, sección Entorno."
}

$config = Get-Content $configPath -Raw | ConvertFrom-Json
$ownerConnection = $config.development.owner

Push-Location $repositoryRoot
try {
    dotnet tool restore | Out-Null
    dotnet ef database update --project src/LabMiddleware.Persistence --connection $ownerConnection
    if ($LASTEXITCODE -ne 0) {
        throw "dotnet ef terminó con error ($LASTEXITCODE)."
    }
}
finally {
    Pop-Location
}
