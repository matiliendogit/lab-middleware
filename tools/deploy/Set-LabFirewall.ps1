#Requires -RunAsAdministrator
<#
.SYNOPSIS
Abre en el firewall de Windows solo lo que usa el middleware (doc 11 §4.2 paso 12, docs/12).

.DESCRIPTION
  - El puerto del equipo, solo desde sus IP: 5151 durante la instalación en paralelo, 5150 desde H14 (R1).
  - El puerto de la web, solo desde la subred de los puestos.
Se puede volver a correr: borra las reglas del grupo LabMiddleware y las crea de nuevo.

.EXAMPLE
.\Set-LabFirewall.ps1 -WorkstationSubnet '172.16.0.0/24'
.\Set-LabFirewall.ps1 -DevicePort 5150 -WorkstationSubnet '172.16.0.0/24'
#>
param(
    [Parameter(Mandatory = $true)] [string] $WorkstationSubnet,
    [int] $DevicePort = 5151,
    [string[]] $DeviceAddresses = @('172.16.0.113'),
    [int] $WebPort = 8080
)

$ErrorActionPreference = 'Stop'
$group = 'LabMiddleware'

Get-NetFirewallRule -Group $group -ErrorAction SilentlyContinue | Remove-NetFirewallRule

New-NetFirewallRule -DisplayName "LabMiddleware - BS-200E (TCP $DevicePort)" -Group $group -Direction Inbound -Protocol TCP `
    -LocalPort $DevicePort -RemoteAddress $DeviceAddresses -Action Allow | Out-Null
New-NetFirewallRule -DisplayName "LabMiddleware - web (TCP $WebPort)" -Group $group -Direction Inbound -Protocol TCP `
    -LocalPort $WebPort -RemoteAddress $WorkstationSubnet -Action Allow | Out-Null

Write-Host "Firewall: $DevicePort desde $($DeviceAddresses -join ', '); $WebPort desde $WorkstationSubnet."
