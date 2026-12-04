#Requires -RunAsAdministrator
<#
.SYNOPSIS
Registra la tarea programada de Windows que corre Backup-LabDatabase.ps1 todos los días (H12, doc 11 §4.2 paso 14).

.DESCRIPTION
La tarea corre con la cuenta del servicio (la de dominio) y su clave, así funciona aunque nadie tenga la sesión
abierta. La clave de lab_owner sale de config\pgpass.conf, que crea Install-LabMiddleware.ps1.

Por defecto corre a las 6:30, antes de la purga de las 7:00 (D20): así el backup tiene la jornada completa que se
va a purgar. El destino debería ser otro disco u otra PC (P-D5); la cuenta tiene que poder escribir ahí.
Se puede volver a correr: reemplaza la tarea.

.EXAMPLE
C:\LabMiddleware\scripts\Register-LabBackupTask.ps1 -ServiceAccount 'DOMINIO\labmiddleware' -Destination '\\OTRA-PC\backups-lab'
#>
param(
    [Parameter(Mandatory = $true)] [string] $ServiceAccount,
    [Parameter(Mandatory = $true)] [string] $Destination,
    [string] $PassFile = 'C:\LabMiddleware\config\pgpass.conf',
    [string] $At = '06:30',
    [string] $TaskName = 'LabMiddleware - backup diario'
)

$ErrorActionPreference = 'Stop'

if (-not (Test-Path $PassFile)) {
    throw "No existe $PassFile. Se crea con Install-LabMiddleware.ps1."
}

$script = Join-Path $PSScriptRoot 'Backup-LabDatabase.ps1'
$arguments = "-NoProfile -ExecutionPolicy Bypass -File `"$script`" -Destination `"$Destination`" -PassFile `"$PassFile`""

$action = New-ScheduledTaskAction -Execute 'powershell.exe' -Argument $arguments
$trigger = New-ScheduledTaskTrigger -Daily -At $At

# Si la PC estaba apagada a esa hora, corre apenas se prende.
$settings = New-ScheduledTaskSettingsSet -StartWhenAvailable

$credential = Get-Credential -UserName $ServiceAccount -Message "Clave de $ServiceAccount, la cuenta que corre el backup"
Register-ScheduledTask -TaskName $TaskName -Action $action -Trigger $trigger -Settings $settings `
    -User $credential.UserName -Password $credential.GetNetworkCredential().Password -Force | Out-Null

Write-Host "Tarea '$TaskName' registrada: todos los días a las $At, a '$Destination', como $ServiceAccount."
Write-Host "La tarea corre $script. Registrala desde C:\LabMiddleware\scripts, no desde el paquete descomprimido."
