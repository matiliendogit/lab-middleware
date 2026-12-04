#Requires -RunAsAdministrator
<#
.SYNOPSIS
Instala una versión nueva sobre una instalada (doc 11 §4.3, docs/12). Se corre como administrador, desde la carpeta
instalacion del paquete nuevo.

.DESCRIPTION
  1. detiene el servicio (mientras tanto el equipo no recibe ACK: hacerlo con el equipo en espera);
  2. hace un backup de la base;
  3. reemplaza el programa, conservando appsettings.Production.json;
  4. aplica las migraciones nuevas;
  5. inicia el servicio y espera que /api/status responda.

Si algo falla después del backup, la vuelta atrás es Restore-LabDatabase.ps1 y el paquete anterior (docs/12).

.EXAMPLE
.\Update-LabMiddleware.ps1
#>
param(
    [string] $InstallRoot = 'C:\LabMiddleware',
    [string] $ServiceName = 'LabMiddleware',
    [string] $DatabaseName = 'lab_middleware',
    [int] $WebPort = 8080
)

$ErrorActionPreference = 'Stop'

$package = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$app = Join-Path $InstallRoot 'app'
$passFile = Join-Path $InstallRoot 'config\pgpass.conf'

if (-not (Get-Service -Name $ServiceName -ErrorAction SilentlyContinue)) {
    throw "El servicio $ServiceName no existe. Para la primera instalación, usá Install-LabMiddleware.ps1."
}

Write-Host "== Deteniendo $ServiceName"
Stop-Service -Name $ServiceName

Write-Host '== Backup antes de actualizar'
& (Join-Path $PSScriptRoot 'Backup-LabDatabase.ps1') -Destination (Join-Path $InstallRoot 'backups') -PassFile $passFile -DatabaseName $DatabaseName

Write-Host "== Reemplazando el programa en $app"
# /MIR deja app igual al paquete (borra lo que ya no va); /XF conserva la configuración de la PC.
robocopy (Join-Path $package 'app') $app /MIR /XF appsettings.Production.json /NFL /NDL /NJH /NJS | Out-Null
if ($LASTEXITCODE -ge 8) {
    throw "robocopy falló ($LASTEXITCODE). El servicio quedó detenido; el backup está en $InstallRoot\backups."
}

# Los scripts también, para que la tarea de backup use la versión nueva.
Copy-Item -Path (Join-Path $PSScriptRoot '*') -Destination (Join-Path $InstallRoot 'scripts') -Force

Write-Host '== Migraciones'
& (Join-Path $PSScriptRoot 'Update-LabDatabase.ps1') -PassFile $passFile -DatabaseName $DatabaseName

Start-Service -Name $ServiceName
& (Join-Path $PSScriptRoot 'Wait-LabMiddleware.ps1') -WebPort $WebPort
