param([string]$Ejecutable = "$PSScriptRoot\..\Host\Enlace.exe")
$ErrorActionPreference = 'Stop'
$exe = (Resolve-Path -LiteralPath $Ejecutable).Path
$clave = 'HKCU:\Software\Mozilla\NativeMessagingHosts\mx.mitiempo'
$destino = Join-Path $env:LOCALAPPDATA 'MiTiempo\Firefox'
$archivo = Join-Path $destino 'mx.mitiempo.json'
if ((Test-Path -LiteralPath $clave) -and (Get-Item -LiteralPath $clave).GetValue('') -ne $archivo) { throw 'Ya existe otro registro. No se reemplazó.' }
New-Item -ItemType Directory -Force -Path $destino | Out-Null
$datos = Get-Content -LiteralPath "$PSScriptRoot\mx.mitiempo.json" -Raw -Encoding UTF8 | ConvertFrom-Json
$datos.path = $exe
[IO.File]::WriteAllText($archivo, ($datos | ConvertTo-Json), [Text.UTF8Encoding]::new($false))
New-Item -Path $clave -Force | Out-Null
Set-Item -LiteralPath $clave -Value $archivo
Write-Output 'Host registrado para tu usuario.'
