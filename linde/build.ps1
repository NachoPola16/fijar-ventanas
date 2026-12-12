# Compila el residente y el cliente de Win+Alt+A con .NET Framework.
param([string]$Destino)
$ErrorActionPreference = 'Stop'
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$cliente = Join-Path (Split-Path $PSScriptRoot) 'linde-pin'
$salidaResidente = $PSScriptRoot
$salidaCliente = $cliente
if ($Destino) {
    $salidaResidente = Join-Path $Destino 'linde'
    $salidaCliente = Join-Path $Destino 'linde-pin'
    New-Item -ItemType Directory -Force $salidaResidente,$salidaCliente | Out-Null
}
$exe = Join-Path $salidaResidente 'linde.exe'
$fuentes = 'Linde.cs','Escritorios.cs','Reglas.cs','Rutas.cs','Disposicion.cs','AtajoEscritorios.cs','VentanaLinde.cs','Ajustes.cs','ControlesLinde.cs','FormAjustes.cs','PanelAnclajes.cs','Actualizaciones.cs' | ForEach-Object { Join-Path $PSScriptRoot $_ }
& $csc /nologo /target:winexe /platform:x64 "/win32icon:$PSScriptRoot\linde.ico" "/out:$exe" /r:System.Windows.Forms.dll /r:System.Drawing.dll $fuentes
if ($LASTEXITCODE -ne 0) { throw "Error al compilar el residente ($LASTEXITCODE)" }
$atajo = Join-Path $salidaCliente 'linde-pin.exe'
& $csc /nologo /target:winexe "/out:$atajo" (Join-Path $cliente 'linde-pin.cs')
if ($LASTEXITCODE -ne 0) { throw "Error al compilar el cliente ($LASTEXITCODE)" }
Get-Item $exe,$atajo | Select-Object Name, Length, LastWriteTime
