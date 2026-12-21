$ErrorActionPreference = 'Stop'
$clave = 'HKCU:\Software\Mozilla\NativeMessagingHosts\mx.mitiempo'
$archivo = Join-Path $env:LOCALAPPDATA 'MiTiempo\Firefox\mx.mitiempo.json'
if (Test-Path -LiteralPath $clave) {
    if ((Get-Item -LiteralPath $clave).GetValue('') -ne $archivo) { throw 'El registro es de otra instalación.' }
    Remove-Item -LiteralPath $clave
}
if (Test-Path -LiteralPath $archivo) { Remove-Item -LiteralPath $archivo }
Write-Output 'Host desregistrado.'
