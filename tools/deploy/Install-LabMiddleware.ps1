#Requires -RunAsAdministrator
<#
.SYNOPSIS
Instala el middleware como servicio de Windows en LABO-05 (H13, docs/12). Se corre una vez, como administrador,
desde la carpeta instalacion del paquete.

.DESCRIPTION
Antes: PostgreSQL 17 instalado y la base creada con New-LabDatabase.ps1 (docs/12).

La primera vez copia el programa y la plantilla de configuración y se detiene: hay que completar
C:\LabMiddleware\app\appsettings.Production.json y volver a correrlo. La segunda vez:
  1. guarda la clave de lab_owner en config\pgpass.conf (migraciones y backups), solo para Administradores y la cuenta;
  2. da permisos a la cuenta del servicio sobre las carpetas y le da "Iniciar sesión como servicio";
  3. crea el origen LabMiddleware en el Visor de eventos;
  4. registra el servicio: inicio automático retrasado, reinicio ante fallas, con la cuenta de dominio;
  5. aplica las migraciones, inicia el servicio y espera que /api/status responda.

Para instalar una versión nueva sobre una instalada, usar Update-LabMiddleware.ps1.

.EXAMPLE
.\Install-LabMiddleware.ps1 -ServiceAccount 'DOMINIO\labmiddleware'
#>
param(
    [Parameter(Mandatory = $true)] [string] $ServiceAccount,
    [string] $InstallRoot = 'C:\LabMiddleware',
    [string] $ServiceName = 'LabMiddleware',
    [string] $DatabaseName = 'lab_middleware',
    [int] $WebPort = 8080
)

$ErrorActionPreference = 'Stop'

# SID de grupos que no cambian de nombre con el idioma de Windows ("Administradores" en español).
$AdministratorsSid = '*S-1-5-32-544'
$SystemSid = '*S-1-5-18'

function Set-PrivateFile([string] $path) {
    # Sin herencia: solo Administradores, SYSTEM y la cuenta del servicio (lectura). Tiene claves.
    icacls $path /inheritance:r /grant:r "$($AdministratorsSid):F" "$($SystemSid):F" "$($ServiceAccount):R" | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "No se pudieron fijar los permisos de $path." }
}

function Grant-FolderAccess([string] $path, [string] $rights) {
    icacls $path /grant "$($ServiceAccount):(OI)(CI)$rights" | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "No se pudieron dar permisos sobre $path a $ServiceAccount." }
}

# sc.exe no da el derecho "Iniciar sesión como servicio": sin él, el servicio no arranca con una cuenta de dominio.
function Grant-ServiceLogonRight {
    $sid = ([System.Security.Principal.NTAccount] $ServiceAccount).Translate([System.Security.Principal.SecurityIdentifier]).Value
    $work = Join-Path $env:TEMP 'labmiddleware-secedit'
    New-Item -ItemType Directory -Force -Path $work | Out-Null
    $exported = Join-Path $work 'actual.inf'
    secedit /export /cfg $exported /areas USER_RIGHTS | Out-Null

    $line = Get-Content $exported | Where-Object { $_ -like 'SeServiceLogonRight*' }
    if ($line -and $line.Contains("*$sid")) {
        return
    }

    $newLine = if ($line) { "$line,*$sid" } else { "SeServiceLogonRight = *$sid" }
    $inf = Join-Path $work 'nuevo.inf'
    @('[Unicode]', 'Unicode=yes', '[Version]', 'signature="$CHICAGO$"', 'Revision=1', '[Privilege Rights]', $newLine) |
        Set-Content -Path $inf -Encoding Unicode
    secedit /configure /db (Join-Path $work 'secedit.sdb') /cfg $inf /areas USER_RIGHTS | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "No se pudo dar 'Iniciar sesión como servicio' a $ServiceAccount." }
    Remove-Item $work -Recurse -Force
}

if (Get-Service -Name $ServiceName -ErrorAction SilentlyContinue) {
    throw "El servicio $ServiceName ya existe. Para instalar una versión nueva, usá Update-LabMiddleware.ps1."
}

$package = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$app = Join-Path $InstallRoot 'app'
$config = Join-Path $InstallRoot 'config'
foreach ($folder in 'app', 'diario', 'pdf-copias', 'backups', 'config', 'scripts') {
    New-Item -ItemType Directory -Force -Path (Join-Path $InstallRoot $folder) | Out-Null
}

Write-Host "== Copiando el programa a $app y los scripts a $InstallRoot\scripts"
Copy-Item -Path (Join-Path $package 'app\*') -Destination $app -Recurse -Force
# La tarea de backup corre desde scripts: así no depende de dónde se descomprimió el paquete.
Copy-Item -Path (Join-Path $PSScriptRoot '*') -Destination (Join-Path $InstallRoot 'scripts') -Force

$settings = Join-Path $app 'appsettings.Production.json'
if (-not (Test-Path $settings)) {
    Copy-Item (Join-Path $PSScriptRoot 'appsettings.Production.example.json') $settings
    Set-PrivateFile $settings
    Write-Host ''
    Write-Host "Falta la configuración. Completá $settings (claves, carpeta compartida, IP) y volvé a correr este script."
    exit 1
}

$pending = Select-String -Path $settings -Pattern '<CLAVE|\\\\SERVIDOR' -List
if ($pending) {
    throw "$settings todavía tiene valores de ejemplo (<CLAVE...> o \\SERVIDOR). Completalo y volvé a correr."
}

Write-Host '== Permisos'
Set-PrivateFile $settings
Grant-FolderAccess $app 'RX'
Grant-FolderAccess (Join-Path $InstallRoot 'diario') 'M'
Grant-FolderAccess (Join-Path $InstallRoot 'pdf-copias') 'M'
Grant-FolderAccess (Join-Path $InstallRoot 'backups') 'M'
Grant-FolderAccess $config 'RX'
Grant-FolderAccess (Join-Path $InstallRoot 'scripts') 'RX'
Grant-ServiceLogonRight

Write-Host '== Clave de lab_owner para migraciones y backups'
$passFile = Join-Path $config 'pgpass.conf'
if (-not (Test-Path $passFile)) {
    $secure = Read-Host 'Clave de lab_owner' -AsSecureString
    $ownerPassword = [System.Net.NetworkCredential]::new('', $secure).Password
    # En pgpass.conf, ":" y "\" de la clave van con "\" adelante.
    $escaped = $ownerPassword.Replace('\', '\\').Replace(':', '\:')
    Set-Content -Path $passFile -Value "localhost:5432:$($DatabaseName):lab_owner:$escaped" -Encoding ASCII
    Set-PrivateFile $passFile
}

Write-Host '== Visor de eventos'
if (-not [System.Diagnostics.EventLog]::SourceExists($ServiceName)) {
    New-EventLog -LogName Application -Source $ServiceName
}

Write-Host '== Migraciones'
& (Join-Path $PSScriptRoot 'Update-LabDatabase.ps1') -PassFile $passFile -DatabaseName $DatabaseName

Write-Host "== Servicio $ServiceName"
$credential = Get-Credential -UserName $ServiceAccount -Message "Clave de $ServiceAccount, la cuenta del servicio"
New-Service -Name $ServiceName `
    -BinaryPathName "`"$app\LabMiddleware.Host.exe`"" `
    -DisplayName 'Middleware de laboratorio (BS-200E)' `
    -Description 'Recibe los resultados del BS-200E, lee los protocolos PDF y sirve la web de los puestos.' `
    -StartupType Automatic `
    -Credential $credential | Out-Null

# Retrasado: arranca después de PostgreSQL. Ante una falla, reintenta al minuto, sin límite de veces por día.
sc.exe config $ServiceName start= delayed-auto | Out-Null
sc.exe failure $ServiceName reset= 86400 actions= restart/60000/restart/60000/restart/60000 | Out-Null

Start-Service -Name $ServiceName
& (Join-Path $PSScriptRoot 'Wait-LabMiddleware.ps1') -WebPort $WebPort
