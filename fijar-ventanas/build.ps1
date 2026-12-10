# Compila el residente y el cliente de Win+Alt+A con .NET Framework.
param([string]$Destino)
$ErrorActionPreference = 'Stop'
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$cliente = Join-Path (Split-Path $PSScriptRoot) 'pin-ventana'
$salidaResidente = $PSScriptRoot
$salidaCliente = $cliente
if ($Destino) {
    $salidaResidente = Join-Path $Destino 'fijar-ventanas'
    $salidaCliente = Join-Path $Destino 'pin-ventana'
    New-Item -ItemType Directory -Force $salidaResidente,$salidaCliente | Out-Null
}
$exe = Join-Path $salidaResidente 'fijar-ventanas.exe'
$fuentes = 'fijar-ventanas.cs','Escritorios.cs','Reglas.cs','Rutas.cs','Ajustes.cs','ControlesLinde.cs','FormAjustes.cs','PanelAnclajes.cs' | ForEach-Object { Join-Path $PSScriptRoot $_ }
& $csc /nologo /target:winexe /platform:x64 "/win32icon:$PSScriptRoot\linde.ico" "/out:$exe" /r:System.Windows.Forms.dll /r:System.Drawing.dll $fuentes
if ($LASTEXITCODE -ne 0) { throw "Error al compilar el residente ($LASTEXITCODE)" }
$atajo = Join-Path $salidaCliente 'pin-ventana.exe'
& $csc /nologo /target:winexe "/out:$atajo" (Join-Path $cliente 'pin-ventana.cs')
if ($LASTEXITCODE -ne 0) { throw "Error al compilar el cliente ($LASTEXITCODE)" }
Get-Item $exe,$atajo | Select-Object Name, Length, LastWriteTime
