<#
.SYNOPSIS
Registra la tarea programada de Windows que corre Backup-LabDatabase.ps1 todos los días (H12, doc 11 §4.2 paso 14).

.DESCRIPTION
La tarea corre con la cuenta que ejecuta este script, que tiene que tener su pgpass.conf (ver Backup-LabDatabase.ps1).
Por defecto corre a las 6:30, antes de la purga de las 7:00 (D20): así el backup tiene la jornada completa que se
va a purgar. Se puede volver a correr: reemplaza la tarea.

.EXAMPLE
.\Register-LabBackupTask.ps1 -Destination 'D:\backups-lab'
#>
param(
    [Parameter(Mandatory = $true)] [string] $Destination,
    [string] $At = '06:30',
    [string] $TaskName = 'LabMiddleware - backup diario'
)

$ErrorActionPreference = 'Stop'

$script = Join-Path $PSScriptRoot 'Backup-LabDatabase.ps1'
$arguments = "-NoProfile -ExecutionPolicy Bypass -File `"$script`" -Destination `"$Destination`""

$action = New-ScheduledTaskAction -Execute 'powershell.exe' -Argument $arguments
$trigger = New-ScheduledTaskTrigger -Daily -At $At

# Si la PC estaba apagada a esa hora, corre apenas se prende.
$settings = New-ScheduledTaskSettingsSet -StartWhenAvailable

Register-ScheduledTask -TaskName $TaskName -Action $action -Trigger $trigger -Settings $settings -Force | Out-Null
Write-Host "Tarea '$TaskName' registrada: todos los días a las $At, a '$Destination'."
