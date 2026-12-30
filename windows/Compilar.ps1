# Compila EITO RGB para Windows x64 y deja un solo archivo en dist.
# Uso, desde cualquier carpeta:  powershell -ExecutionPolicy Bypass -File windows\Compilar.ps1
# Requiere el SDK de .NET 10. La primera vez descarga de nuget.org los paquetes fijados en packages.lock.json.
[CmdletBinding()]
param([switch]$SinPruebas)
$ErrorActionPreference = 'Stop'
$raiz = $PSScriptRoot
$dist = Join-Path (Split-Path $raiz) 'dist'
$salida = Join-Path $raiz 'artifacts\publicado'

function Invoke-Dotnet([string[]]$Argumentos) {
    & dotnet @Argumentos
    if ($LASTEXITCODE -ne 0) { throw "dotnet $($Argumentos[0]) termino con el codigo $LASTEXITCODE." }
}

if (-not $SinPruebas) {
    Invoke-Dotnet @('test', "$raiz\Tests\EitoRgb.Tests.csproj", '--nologo', '-v', 'q')
}
if (Test-Path $salida) { Remove-Item $salida -Recurse -Force -Confirm:$false }
Invoke-Dotnet @('publish', "$raiz\App\EitoRgb.App.csproj", '-c', 'Release', '-o', $salida, '--nologo', '-v', 'q')

$archivos = @(Get-ChildItem $salida -File)
if ($archivos.Count -ne 1 -or $archivos[0].Name -ne 'EITO RGB.exe') {
    throw "Se esperaba un solo archivo y se obtuvieron: $($archivos.Name -join ', ')"
}
New-Item -ItemType Directory -Force $dist | Out-Null
$destino = Join-Path $dist 'EITO RGB.exe'
try { Copy-Item $archivos[0].FullName $destino -Force }
catch [System.IO.IOException] { throw 'No se pudo reemplazar EITO RGB.exe. Cierra la aplicacion y vuelve a compilar.' }
$exe = Get-Item $destino
[pscustomobject]@{
    Archivo = $exe.FullName
    MB = [math]::Round($exe.Length / 1MB, 1)
    Version = $exe.VersionInfo.ProductVersion
    SHA256 = (Get-FileHash $destino -Algorithm SHA256).Hash
} | Format-List
