<#
.SYNOPSIS
Aplica las migraciones pendientes con migraciones\efbundle.exe y el rol dueño (lab_owner) (H13).

.DESCRIPTION
LABO-05 no tiene el SDK de .NET: el paquete trae efbundle.exe, armado por Publish-LabMiddleware.ps1, que aplica
solo lo que falta. El servicio nunca migra: se conecta con lab_app, que no puede cambiar el esquema (CLAUDE.md).

La clave de lab_owner sale del archivo de claves de PostgreSQL (-PassFile, el mismo que usan los backups). Si no se
indica, se pide. Nunca va en la línea de comandos.

.EXAMPLE
.\Update-LabDatabase.ps1 -PassFile C:\LabMiddleware\config\pgpass.conf
#>
param(
    [string] $PassFile,
    [string] $DatabaseName = 'lab_middleware',
    [string] $User = 'lab_owner',
    [string] $BundlePath = (Join-Path $PSScriptRoot '..\migraciones\efbundle.exe')
)

$ErrorActionPreference = 'Stop'

if (-not (Test-Path $BundlePath)) {
    throw "No se encontró efbundle.exe en '$BundlePath'."
}

# Npgsql toma la clave de PGPASSFILE o de PGPASSWORD si no está en la cadena de conexión.
if ($PassFile) {
    $env:PGPASSFILE = $PassFile
}
else {
    $secure = Read-Host "Clave de $User" -AsSecureString
    $env:PGPASSWORD = [System.Net.NetworkCredential]::new('', $secure).Password
}

try {
    & $BundlePath --connection "Host=localhost;Port=5432;Database=$DatabaseName;Username=$User"
    if ($LASTEXITCODE -ne 0) {
        throw "efbundle.exe terminó con error ($LASTEXITCODE)."
    }

    Write-Host "Migraciones al día en '$DatabaseName'."
}
finally {
    Remove-Item Env:PGPASSFILE, Env:PGPASSWORD -ErrorAction SilentlyContinue
}
