<#
.SYNOPSIS
Hace un backup de la base del middleware con pg_dump y borra los backups viejos (H12, doc 11 §4.2 paso 14).

.DESCRIPTION
Usa el rol dueño (lab_owner), el único que puede leer todas las tablas. La clave no se pasa por la línea de
comandos: va en un archivo de claves de PostgreSQL (-PassFile; en LABO-05, C:\LabMiddleware\config\pgpass.conf,
que crea Install-LabMiddleware.ps1), que es lo que usa la tarea programada. Para una prueba a mano también sirve la
variable de entorno PGPASSWORD.

El destino debería ser otro disco u otra PC (P-D5, pendiente del laboratorio): si se rompe el disco de LABO-05,
un backup en el mismo disco no sirve.

.EXAMPLE
.\Backup-LabDatabase.ps1 -Destination 'D:\backups-lab' -PassFile 'C:\LabMiddleware\config\pgpass.conf'
#>
param(
    [Parameter(Mandatory = $true)] [string] $Destination,
    [string] $PassFile,
    [string] $DatabaseName = 'lab_middleware',
    [string] $User = 'lab_owner',
    [int] $KeepDays = 14,
    [string] $PgDumpPath = 'C:\Program Files\PostgreSQL\17\bin\pg_dump.exe'
)

$ErrorActionPreference = 'Stop'

if (-not (Test-Path $PgDumpPath)) {
    throw "No se encontró pg_dump en '$PgDumpPath'. Indicá la ruta con -PgDumpPath."
}

if ($PassFile) {
    $env:PGPASSFILE = $PassFile
}

New-Item -ItemType Directory -Force -Path $Destination | Out-Null
$timestamp = Get-Date -Format 'yyyyMMdd_HHmm'
$backupFile = Join-Path $Destination "$($DatabaseName)_$timestamp.backup"

# Formato propio de pg_dump (-Fc): comprimido, y pg_restore puede restaurarlo en una base vacía.
& $PgDumpPath -h localhost -U $User -Fc -f $backupFile $DatabaseName
if ($LASTEXITCODE -ne 0) {
    throw "pg_dump terminó con error ($LASTEXITCODE). No se borró ningún backup viejo."
}

Write-Host "Backup listo: $backupFile"

# Solo después de un backup bueno se borran los viejos: así nunca se queda sin ninguno.
$oldest = (Get-Date).AddDays(-$KeepDays)
Get-ChildItem -Path $Destination -Filter "$($DatabaseName)_*.backup" |
    Where-Object { $_.LastWriteTime -lt $oldest } |
    ForEach-Object {
        Remove-Item $_.FullName
        Write-Host "Borrado por viejo: $($_.Name)"
    }
