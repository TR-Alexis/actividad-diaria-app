$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem
Add-Type -AssemblyName System.IO.Compression
$directorio=Join-Path $PSScriptRoot 'artifacts'
$binarios=Join-Path $directorio 'MiTiempo-win-x64'
if (-not (Test-Path -LiteralPath "$binarios\MiTiempo.exe")) { throw 'Ejecuta Publicar.ps1 primero.' }
function Crear-PaqueteMiTiempo([string]$Nombre,[string]$Raiz,[System.IO.FileInfo[]]$Archivos) {
    $ruta=Join-Path $directorio "$Nombre.zip"
    $salida=[IO.File]::Create($ruta)
    try {
        $zip=[IO.Compression.ZipArchive]::new($salida,[IO.Compression.ZipArchiveMode]::Create,$true)
        try {
            foreach($archivo in $Archivos) {
                $relativo=$archivo.FullName.Substring($Raiz.Length+1).Replace('\','/')
                [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip,$archivo.FullName,"$Nombre/$relativo",[IO.Compression.CompressionLevel]::Optimal) | Out-Null
            }
        } finally { $zip.Dispose() }
    } finally { $salida.Dispose() }
    $lectura=[IO.Compression.ZipFile]::OpenRead($ruta)
    try {
        if($lectura.Entries.Count -ne $Archivos.Count) {throw 'Archivo ZIP incompleto.'}
        if($Nombre -eq 'MiTiempo-win-x64') {
            foreach($p in 'MiTiempo.exe','MiTiempo.dll','Host/Enlace.exe','Firefox/dist/fondo.js','Firefox/dist/manifest.json','README.md','PRUEBA-MANUAL.md','e_sqlite3.dll','coreclr.dll','libSkiaSharp.dll'){
                if(-not $lectura.GetEntry("$Nombre/$p")){throw "Falta $p"}
            }
        }
    } finally { $lectura.Dispose() }
    Get-Item -LiteralPath $ruta | Select-Object FullName,Length
}
$entrega=Get-ChildItem -LiteralPath $binarios -File -Recurse | Where-Object { $_.Extension -notin '.pdb','.log','.db','.bak','.png' }
$codigo=Get-ChildItem -LiteralPath $PSScriptRoot -File -Recurse -Force | Where-Object {
    $path=$_.FullName.Substring($PSScriptRoot.Length+1)
    $path -notmatch '(^|\\)(bin|obj|node_modules|dist|artifacts|\.git|\.vs|\.tmp)(\\|$)' -and
    ($_.Extension -in '.slnx','.csproj','.props','.cs','.xaml','.ico','.md','.ps1','.ts','.mjs','.csv','.json' -or $_.Name -eq '.gitignore')
}
Crear-PaqueteMiTiempo 'MiTiempo-codigo' $PSScriptRoot $codigo
Crear-PaqueteMiTiempo 'MiTiempo-win-x64' $binarios $entrega
