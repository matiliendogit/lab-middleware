<#
.SYNOPSIS
Restaura un backup de Backup-LabDatabase.ps1 en una base vacía (H12).

.DESCRIPTION
La base de destino tiene que existir y estar vacía: se crea con New-LabDatabase.ps1, sin aplicar migraciones.
El backup trae las tablas, los datos, el historial de migraciones y los permisos de lab_app y lab_purge.
Usa el rol dueño (lab_owner); la clave, como en Backup-LabDatabase.ps1 (pgpass.conf o PGPASSWORD).

Para volver a una versión anterior en LABO-05: detener el servicio, crear una base vacía, restaurar ahí y apuntar
la cadena de conexión a esa base (doc 11 §4.3).

.EXAMPLE
.\Restore-LabDatabase.ps1 -BackupFile 'D:\backups-lab\lab_middleware_20261204_0630.backup' -DatabaseName lab_middleware_restaurada
#>
param(
    [Parameter(Mandatory = $true)] [string] $BackupFile,
    [Parameter(Mandatory = $true)] [string] $DatabaseName,
    [string] $User = 'lab_owner',
    [string] $PgRestorePath = 'C:\Program Files\PostgreSQL\17\bin\pg_restore.exe'
)

$ErrorActionPreference = 'Stop'

if (-not (Test-Path $PgRestorePath)) {
    throw "No se encontró pg_restore en '$PgRestorePath'. Indicá la ruta con -PgRestorePath."
}

if (-not (Test-Path $BackupFile)) {
    throw "No existe el backup '$BackupFile'."
}

# --exit-on-error: si la base no está vacía (o falla cualquier paso), se detiene en lugar de dejar una mezcla.
& $PgRestorePath -h localhost -U $User -d $DatabaseName --exit-on-error $BackupFile
if ($LASTEXITCODE -ne 0) {
    throw "pg_restore terminó con error ($LASTEXITCODE). ¿La base '$DatabaseName' estaba vacía?"
}

Write-Host "Backup restaurado en '$DatabaseName'."
