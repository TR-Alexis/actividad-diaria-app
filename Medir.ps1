param([ValidateRange(10,3600)][int]$Segundos = 60, [int]$IdProceso=0)
$ErrorActionPreference = 'Stop'
$proceso = if ($IdProceso) { Get-Process -Id $IdProceso } else { Get-Process -Name 'MiTiempo' }
if (@($proceso).Count -ne 1) { throw 'Indica -IdProceso para una unica instancia de MiTiempo.' }
function Obtener-MuestraMiTiempo {
    $p = Get-Process -Id $proceso.Id
    $io = Get-CimInstance -ClassName Win32_Process -Filter "ProcessId=$($p.Id)"
    if (-not $io) { throw 'No se pudieron consultar las operaciones de entrada y salida.' }
    [pscustomobject]@{Cpu=$p.TotalProcessorTime.TotalSeconds; RAM=$p.WorkingSet64; Bytes=[long]$io.WriteTransferCount; Operaciones=[long]$io.WriteOperationCount}
}
$inicio = Obtener-MuestraMiTiempo
$reloj = [Diagnostics.Stopwatch]::StartNew()
Start-Sleep -Seconds $Segundos
$fin = Obtener-MuestraMiTiempo
$duracion = $reloj.Elapsed.TotalSeconds
[pscustomobject]@{
    Segundos=[math]::Round($duracion,1)
    CPU_porcentaje_total=[math]::Round(100*($fin.Cpu-$inicio.Cpu)/$duracion/[Environment]::ProcessorCount,4)
    CPU_segundos=[math]::Round($fin.Cpu-$inicio.Cpu,4)
    RAM_MiB_inicio=[math]::Round($inicio.RAM/1MB,1)
    RAM_MiB_fin=[math]::Round($fin.RAM/1MB,1)
    Bytes_escritos=$fin.Bytes-$inicio.Bytes
    Operaciones_escritura=$fin.Operaciones-$inicio.Operaciones
}
