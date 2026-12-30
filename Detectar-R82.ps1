# Windows 11. Consulta inventario sin abrir el dispositivo ni capturar pulsaciones.
[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
$pnputil = Join-Path $env:SystemRoot 'System32\pnputil.exe'
$hardware = 'USB\VID_3151&PID_502D'
$lines = & $pnputil /enum-devices /connected /deviceid $hardware /deviceids
if ($LASTEXITCODE -ne 0) { throw "PnPUtil devolvio el codigo $LASTEXITCODE. No se pudo consultar el inventario." }
$text = $lines -join [Environment]::NewLine
$ids = [regex]::Matches($text, '(?i)USB\\VID_3151&PID_502D&REV_([0-9a-f]{4})\b')
$revisions = @($ids | ForEach-Object { $_.Groups[1].Value.ToUpperInvariant() } | Sort-Object -Unique)
$instances = [regex]::Matches($text, '(?i)USB\\VID_3151&PID_502D\\').Count
[pscustomobject]@{
    CandidatosConectados = $instances
    USB = '3151:502D'
    Revisiones = $revisions -join ', '
    CoincideConReferencia = ($instances -eq 1 -and $revisions.Count -eq 1 -and $revisions[0] -eq '0507')
    RGBEnTiempoReal = 'Sin verificar'
    Metodo = 'Inventario PnP de Windows. Solo lectura.'
}
