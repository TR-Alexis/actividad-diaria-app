param([switch]$Medir)
$ErrorActionPreference = 'Stop'
$exe = Join-Path $PSScriptRoot 'artifacts\MiTiempo-win-x64\MiTiempo.exe'
$salida = Join-Path $PSScriptRoot 'artifacts\Pruebas'
$env:MITIEMPO_INFORME = (New-Item -ItemType Directory -Path $salida -Force).FullName
try {
    $p = Start-Process -FilePath $exe -ArgumentList '--verificar' -WindowStyle Hidden -PassThru
    if (-not $p.WaitForExit(30000)) { throw 'Tiempo excedido al renderizar la interfaz' }
    Get-Content -LiteralPath "$salida\verificacion.log" -Encoding UTF8
    if ($p.ExitCode) { throw 'Fallo de prueba WPF' }
    if ($Medir) {
        $p = Start-Process -FilePath $exe -ArgumentList '--verificar','--reposo' -WindowStyle Hidden -PassThru
        Start-Sleep -Seconds 4
        & "$PSScriptRoot\Medir.ps1" -IdProceso $p.Id -Segundos 60
        if (-not $p.WaitForExit(18000) -or $p.ExitCode) { throw 'Fallo de prueba de reposo' }
    }
} finally { Remove-Item Env:MITIEMPO_INFORME -ErrorAction SilentlyContinue }
