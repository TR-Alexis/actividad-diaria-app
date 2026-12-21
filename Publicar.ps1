param([switch]$SinCompilar)
$ErrorActionPreference = 'Stop'
Push-Location -LiteralPath $PSScriptRoot
try {
    if (-not $SinCompilar) { & "$PSScriptRoot\Compilar.ps1" }
    $destino = Join-Path $PSScriptRoot 'artifacts\MiTiempo-win-x64'
    $hostLocal = Join-Path $destino 'Host'
    $extension = Join-Path $destino 'Firefox'
    dotnet publish MiTiempo/MiTiempo.csproj -c Release -r win-x64 --self-contained true --no-restore -p:DebugType=None -o $destino
    if ($LASTEXITCODE) { throw 'Fallo de publicacion de escritorio' }
    dotnet publish Enlace/Enlace.csproj -c Release -r win-x64 --self-contained true --no-restore -p:DebugType=None -o $hostLocal
    if ($LASTEXITCODE) { throw 'Fallo de publicacion del host' }
    New-Item -ItemType Directory -Path "$extension\dist" -Force | Out-Null
    foreach ($nombre in 'Registrar.ps1','Desregistrar.ps1','mx.mitiempo.json','dist\manifest.json','dist\fondo.js') {
        Copy-Item -LiteralPath ".\Firefox\$nombre" -Destination "$extension\$nombre" -Force
    }
    Compress-Archive -LiteralPath "$extension\dist\manifest.json","$extension\dist\fondo.js" -DestinationPath "$extension\MiTiempo-Firefox.zip" -Force
    foreach ($nombre in 'README.md','PRUEBA-MANUAL.md','Ejemplos','Medir.ps1') {
        if (Test-Path -LiteralPath $nombre) { Copy-Item -LiteralPath $nombre -Destination $destino -Recurse -Force }
    }
    $env:MITIEMPO_HOST = Join-Path $hostLocal 'Enlace.exe'
    try {
        dotnet test Pruebas/Pruebas.csproj -c Release --no-build --no-restore
        if ($LASTEXITCODE) { throw 'Fallo de pruebas con host autocontenido' }
    } finally {
        Remove-Item Env:MITIEMPO_HOST -ErrorAction SilentlyContinue
    }
    Write-Output "$destino\MiTiempo.exe"
} finally {
    Pop-Location
}
