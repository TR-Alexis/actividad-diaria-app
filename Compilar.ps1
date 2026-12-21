$ErrorActionPreference = "Stop"
Push-Location -LiteralPath $PSScriptRoot
try {
    dotnet restore MiTiempo.slnx -r win-x64 --locked-mode
    if ($LASTEXITCODE) { throw 'Fallo de restauracion .NET' }
    dotnet build MiTiempo.slnx -c Release --no-restore
    if ($LASTEXITCODE) { throw 'Fallo de compilacion .NET' }
    dotnet test Pruebas/Pruebas.csproj -c Release --no-build --no-restore
    if ($LASTEXITCODE) { throw 'Fallo en las pruebas del motor' }
    npm.cmd --prefix Firefox ci --ignore-scripts --no-audit --no-fund
    if ($LASTEXITCODE) { throw 'Fallo de instalacion de TypeScript' }
    npm.cmd --prefix Firefox test
    if ($LASTEXITCODE) { throw 'Fallo en la extension' }
} finally {
    Pop-Location
}
