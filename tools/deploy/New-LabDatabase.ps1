<#
.SYNOPSIS
Crea los roles del middleware (lab_owner, lab_app, lab_purge) y una base, con create-database.sql.

.DESCRIPTION
Se corre una vez por base, en la PC donde está PostgreSQL (doc 11 §4.2, paso 6). Pide la clave del usuario
postgres, salvo que ya esté en la variable de entorno PGPASSWORD. Se puede volver a correr: no borra nada,
pero vuelve a fijar las claves de los roles, que son las mismas para todas las bases del servidor.

Las tablas no las crea este script: las crea la migración, con el rol lab_owner (ver CLAUDE.md).

.EXAMPLE
.\New-LabDatabase.ps1 -DatabaseName lab_middleware -OwnerPassword '...' -AppPassword '...' -PurgePassword '...'
#>
param(
    [string] $DatabaseName = 'lab_middleware',
    [string] $PsqlPath = 'C:\Program Files\PostgreSQL\17\bin\psql.exe',
    [string] $AdminUser = 'postgres',
    [Parameter(Mandatory = $true)] [string] $OwnerPassword,
    [Parameter(Mandatory = $true)] [string] $AppPassword,
    [Parameter(Mandatory = $true)] [string] $PurgePassword
)

$ErrorActionPreference = 'Stop'

if (-not (Test-Path $PsqlPath)) {
    throw "No se encontró psql en '$PsqlPath'. Indicá la ruta con -PsqlPath."
}

$sqlFile = Join-Path $PSScriptRoot 'create-database.sql'

# Las claves viajan por variables de entorno de este proceso, no por la línea de comandos (create-database.sql las lee con \getenv).
$env:LAB_OWNER_PASSWORD = $OwnerPassword
$env:LAB_APP_PASSWORD = $AppPassword
$env:LAB_PURGE_PASSWORD = $PurgePassword

try {
    & $PsqlPath -h localhost -U $AdminUser -d postgres -v "db_name=$DatabaseName" -f $sqlFile
    if ($LASTEXITCODE -ne 0) {
        throw "psql terminó con error ($LASTEXITCODE)."
    }

    Write-Host "Base '$DatabaseName' y roles listos."
}
finally {
    Remove-Item Env:LAB_OWNER_PASSWORD, Env:LAB_APP_PASSWORD, Env:LAB_PURGE_PASSWORD -ErrorAction SilentlyContinue
}
