<#
.SYNOPSIS
Arma el paquete de instalación para LABO-05 (H13): front, Host autocontenido, migraciones, simulador y scripts.

.DESCRIPTION
Se corre en la PC de desarrollo, desde la raíz del repositorio o desde cualquier lado. Hace todo en orden, para no
publicar nunca un front viejo (doc 11 H13):
  1. compila el front (npm ci y npm run build, que deja los archivos en wwwroot del Host);
  2. publica el Host para win-x64, autocontenido: LABO-05 no necesita .NET ni Node.js;
  3. arma efbundle.exe, que aplica las migraciones sin el SDK;
  4. publica Bs200eSim, con sus mocks, para la prueba en LABO-05;
  5. copia los scripts de tools/deploy y la plantilla de configuración;
  6. comprime todo en artifacts\LabMiddleware-<versión>.zip.

La versión sale de Directory.Build.props. artifacts\ está fuera de git.

.EXAMPLE
.\tools\deploy\Publish-LabMiddleware.ps1
#>
$ErrorActionPreference = 'Stop'

function Invoke-Step([string] $description, [scriptblock] $command) {
    Write-Host "== $description"
    & $command
    if ($LASTEXITCODE -ne 0) {
        throw "Falló: $description ($LASTEXITCODE)."
    }
}

$repositoryRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$buildProps = Get-Content (Join-Path $repositoryRoot 'Directory.Build.props') -Raw
$version = [regex]::Match($buildProps, '<Version>([^<]+)</Version>').Groups[1].Value
if (-not $version) {
    throw 'No se encontró <Version> en Directory.Build.props.'
}

$packageName = "LabMiddleware-$version"
$output = Join-Path $repositoryRoot "artifacts\$packageName"
if (Test-Path $output) {
    Remove-Item $output -Recurse -Force
}

Push-Location $repositoryRoot
try {
    Push-Location web
    try {
        Invoke-Step 'Front: npm ci' { npm ci }
        Invoke-Step 'Front: npm run build' { npm run build }
    }
    finally {
        Pop-Location
    }

    Invoke-Step 'Host: dotnet publish' {
        dotnet publish src/LabMiddleware.Host -c Release -r win-x64 --self-contained -o "$output\app"
    }

    if (-not (Test-Path "$output\app\wwwroot\index.html")) {
        throw 'La publicación no tiene el front (app\wwwroot\index.html).'
    }

    # La plantilla tiene claves de ejemplo: nunca se deja un appsettings.Production.json real en el paquete.
    Remove-Item "$output\app\appsettings.Production.json" -ErrorAction SilentlyContinue
    Remove-Item "$output\app\appsettings.Development.json" -ErrorAction SilentlyContinue

    Invoke-Step 'Migraciones: efbundle.exe' {
        dotnet tool restore
        dotnet ef migrations bundle --project src/LabMiddleware.Persistence --self-contained -r win-x64 --force -o "$output\migraciones\efbundle.exe"
    }

    Invoke-Step 'Simulador: dotnet publish' {
        dotnet publish tools/Bs200eSim -c Release -r win-x64 --self-contained -o "$output\simulador"
    }

    Write-Host '== Scripts de instalación'
    New-Item -ItemType Directory -Force -Path "$output\instalacion" | Out-Null
    # Todo tools\deploy menos este script, que solo sirve en la PC de desarrollo.
    Get-ChildItem 'tools\deploy' -File |
        Where-Object { $_.Name -ne 'Publish-LabMiddleware.ps1' } |
        Copy-Item -Destination "$output\instalacion"
    Copy-Item 'docs\12-guia-instalacion-labo-05.md' "$output\LEEME-instalacion.md"

    Write-Host '== Zip'
    $zip = "$output.zip"
    Remove-Item $zip -ErrorAction SilentlyContinue
    Compress-Archive -Path "$output\*" -DestinationPath $zip
}
finally {
    Pop-Location
}

Write-Host "Paquete listo: $zip"
