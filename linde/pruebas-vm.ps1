# Display sleep/wake checks of the real linde.exe in a throwaway Windows VM (see the winlab tool): run it in the VM's
# interactive session with linde.exe and an empty portable.flag in the same folder (.\pruebas-vm.ps1 -Dir C:\probes\lindeprueba).
# Results land in resultado.txt next to it. The monitor section runs when the VM has at least three screens (a Virtual Display
# Driver adapter with two monitors next to the VM's own display); DisplaySwitch /internal and /extend stand in for unplugging and replugging.
# Mixed DPI and a remote session still need real hardware.
param([string]$Dir = 'C:\probes\lindeprueba')
$ErrorActionPreference = 'Stop'
$dir = $Dir
$salida = Join-Path $dir 'resultado.txt'
Add-Type @"
using System;using System.Text;using System.Runtime.InteropServices;
public static class Lab {
  [StructLayout(LayoutKind.Sequential, CharSet=CharSet.Ansi)] public struct DEVMODE {
    [MarshalAs(UnmanagedType.ByValTStr, SizeConst=32)] public string dmDeviceName;
    public short dmSpecVersion, dmDriverVersion, dmSize, dmDriverExtra; public int dmFields;
    public int dmPositionX, dmPositionY, dmDisplayOrientation, dmDisplayFixedOutput;
    public short dmColor, dmDuplex, dmYResolution, dmTTOption, dmCollate;
    [MarshalAs(UnmanagedType.ByValTStr, SizeConst=32)] public string dmFormName;
    public short dmLogPixels; public int dmBitsPerPel, dmPelsWidth, dmPelsHeight, dmDisplayFlags, dmDisplayFrequency;
    public int dmICMMethod, dmICMIntent, dmMediaType, dmDitherType, dmReserved1, dmReserved2, dmPanningWidth, dmPanningHeight; }
  [DllImport("user32.dll", CharSet=CharSet.Ansi)] static extern bool EnumDisplaySettings(string d, int m, ref DEVMODE dm);
  [DllImport("user32.dll", CharSet=CharSet.Ansi)] static extern int ChangeDisplaySettings(ref DEVMODE dm, int f);
  public static int[] Actual() { var d = new DEVMODE(); d.dmSize = (short)Marshal.SizeOf(d); EnumDisplaySettings(null, -1, ref d); return new[]{d.dmPelsWidth, d.dmPelsHeight}; }
  public delegate bool P(IntPtr h, IntPtr l);
  [DllImport("user32.dll")] static extern bool EnumWindows(P f, IntPtr l);
  [DllImport("user32.dll", CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
  [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr a, int x, int y, int cx, int cy, uint f);
  [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out int[] r);
  [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
  [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
  [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int c);
  [DllImport("user32.dll")] public static extern int GetSystemMetrics(int i);
  [DllImport("user32.dll", CharSet=CharSet.Ansi)] static extern int ChangeDisplaySettingsEx(string dev, ref DEVMODE dm, IntPtr hw, int f, IntPtr l);
  [DllImport("user32.dll", CharSet=CharSet.Ansi)] static extern int ChangeDisplaySettingsEx(string dev, IntPtr dm, IntPtr hw, int f, IntPtr l);
  // Moves a monitor in the virtual screen (stored, applied by Aplicar).
  public static int Mover(string dev, int x, int y) { var d = new DEVMODE(); d.dmSize = (short)Marshal.SizeOf(d); EnumDisplaySettings(dev, -1, ref d);
    d.dmPositionX = x; d.dmPositionY = y; d.dmFields = 0x20; return ChangeDisplaySettingsEx(dev, ref d, IntPtr.Zero, 0x1 | 0x10000000, IntPtr.Zero); }
  public static int Aplicar() { return ChangeDisplaySettingsEx(null, IntPtr.Zero, IntPtr.Zero, 0, IntPtr.Zero); }
  public static IntPtr Buscar(string t) { IntPtr r = IntPtr.Zero; EnumWindows((h, l) => { var s = new StringBuilder(256); GetWindowText(h, s, 256); if (s.ToString() == t) { r = h; return false; } return true; }, IntPtr.Zero); return r; }
  public static int[] Sitio(IntPtr h) { RECT r; GetWindowRect(h, out r); return new[]{r.L, r.T, r.R - r.L, r.B - r.T}; }
}
"@
$res = New-Object System.Collections.Generic.List[string]
function Anota($m) { $res.Add($m); $res | Set-Content $salida -Encoding UTF8 }
function Cerca($a, $b) { for ($i = 0; $i -lt 4; $i++) { if ([math]::Abs($a[$i] - $b[$i]) -gt 6) { return $false } }; $true }
function Prueba($nombre, $ok, $detalle) { Anota ((@('FALLA', 'OK')[[int][bool]$ok]) + ' ' + $nombre + ' ' + $detalle) }

Get-Process linde, conhost -ErrorAction SilentlyContinue | Where-Object { $_.Name -eq 'linde' } | Stop-Process -Force
Remove-Item "$dir\data" -Recurse -Force -ErrorAction SilentlyContinue
New-Item -ItemType Directory "$dir\data" | Out-Null
'<ajustes atajo="true" orden="true" monitores="true" todas="true" />' | Set-Content "$dir\data\ajustes.xml" -Encoding UTF8

$orig = [Lab]::Actual(); $W = $orig[0]; $H = $orig[1]
Anota "Resolucion inicial: ${W}x${H}"
if ($W -lt 1000 -or $H -lt 700) { Anota 'FALLA la resolucion inicial es demasiado pequena para la prueba'; return }
foreach ($t in 'LabA', 'LabB') { Start-Process conhost.exe -ArgumentList "cmd /k title $t" }
Start-Sleep 3
$a = [Lab]::Buscar('LabA'); $b = [Lab]::Buscar('LabB')
if ($a -eq [IntPtr]::Zero -or $b -eq [IntPtr]::Zero) { Anota 'FALLA no se abrieron las ventanas de prueba'; return }
$ya = @(($W - 470), ($H - 390), 420, 300); $yb = @(($W - 940), ($H - 390), 420, 300)
[Lab]::SetWindowPos($a, [IntPtr]::Zero, $ya[0], $ya[1], $ya[2], $ya[3], 0x14) | Out-Null
[Lab]::SetWindowPos($b, [IntPtr]::Zero, $yb[0], $yb[1], $yb[2], $yb[3], 0x14) | Out-Null
Start-Process "$dir\linde.exe" -ArgumentList '--bandeja'
Start-Sleep 14   # Linde waits 5 s after start and records every 2 s

# 1) display off / on (simulated) with a window moved while the screens are off
& "$dir\linde.exe" --simular apagar; Start-Sleep 2
[Lab]::SetWindowPos($a, [IntPtr]::Zero, 10, 10, 300, 200, 0x14) | Out-Null
Start-Sleep 1
& "$dir\linde.exe" --simular encender; Start-Sleep 28
Prueba 'A vuelve a su sitio tras apagar y encender' (Cerca ([Lab]::Sitio($a)) $ya) ('A=' + ([Lab]::Sitio($a) -join ','))

# 2) minimized while the screens are off comes back; minimized beforehand stays minimized
& "$dir\linde.exe" --simular apagar; Start-Sleep 2
[Lab]::ShowWindow($b, 6) | Out-Null; Start-Sleep 1
& "$dir\linde.exe" --simular encender; Start-Sleep 28
Prueba 'B minimizada al apagar vuelve' ([Lab]::Sitio($b)[0] -gt -30000) ('B=' + ([Lab]::Sitio($b) -join ','))
[Lab]::ShowWindow($a, 6) | Out-Null; Start-Sleep 6
& "$dir\linde.exe" --simular apagar; Start-Sleep 2
& "$dir\linde.exe" --simular encender; Start-Sleep 28
Prueba 'A minimizada a proposito se queda minimizada' ([Lab]::Sitio($a)[0] -lt -30000) ('A=' + ([Lab]::Sitio($a) -join ','))

# 3) unplug and replug: single-screen time must not overwrite the positions of the full arrangement
if ([Lab]::GetSystemMetrics(80) -ge 3) {
    Add-Type -AssemblyName System.Windows.Forms
    $pantallas = [System.Windows.Forms.Screen]::AllScreens
    $mapa = @{}
    foreach ($t in 'LabC', 'LabD', 'LabE') { Start-Process conhost.exe -ArgumentList "cmd /k title $t" }
    Start-Sleep 3
    $sitios = @{ LabC = @(100, 100, 420, 300); LabD = @(($pantallas[1].Bounds.X + 60), 100, 420, 300); LabE = @(($pantallas[2].Bounds.X + 60), 150, 420, 300) }
    foreach ($k in $sitios.Keys) { [Lab]::SetWindowPos([Lab]::Buscar($k), [IntPtr]::Zero, $sitios[$k][0], $sitios[$k][1], $sitios[$k][2], $sitios[$k][3], 0x14) | Out-Null }
    Start-Sleep 14
    & "$env:WINDIR\System32\DisplaySwitch.exe" /internal
    Start-Sleep 40    # long enough for Linde to record the single-screen arrangement
    & "$env:WINDIR\System32\DisplaySwitch.exe" /extend
    Start-Sleep 30
    foreach ($k in 'LabC', 'LabD', 'LabE') {
        $ahora = [Lab]::Sitio([Lab]::Buscar($k))
        Prueba "$k vuelve a su sitio tras desconectar y reconectar pantallas" (Cerca $ahora $sitios[$k]) ("$k=" + ($ahora -join ',') + ' esperado ' + ($sitios[$k] -join ','))
    }

    # 4) the same monitors arranged another way (here both virtual ones to the left of the main screen): windows follow their monitor
    $x2 = $pantallas[1].Bounds.X; $x3 = $pantallas[2].Bounds.X; $ancho = $pantallas[1].Bounds.Width
    $d2 = (-2 * $ancho) - $x2; $d3 = (-$ancho) - $x3   # shifts of the second and third monitors
    [Lab]::Mover('\\.\DISPLAY2', -2 * $ancho, 0) | Out-Null; [Lab]::Mover('\\.\DISPLAY3', -$ancho, 0) | Out-Null
    $r = [Lab]::Aplicar(); Anota "Monitores virtuales reordenados a la izquierda (codigo $r)"
    Start-Sleep 30
    $esperado = @{ LabC = $sitios.LabC; LabD = @(($sitios.LabD[0] + $d2), $sitios.LabD[1], 420, 300); LabE = @(($sitios.LabE[0] + $d3), $sitios.LabE[1], 420, 300) }
    foreach ($k in 'LabC', 'LabD', 'LabE') {
        $ahora = [Lab]::Sitio([Lab]::Buscar($k))
        Prueba "$k sigue a su monitor al reordenar las pantallas" (Cerca $ahora $esperado[$k]) ("$k=" + ($ahora -join ',') + ' esperado ' + ($esperado[$k] -join ','))
    }
    [Lab]::Mover('\\.\DISPLAY2', $x2, 0) | Out-Null; [Lab]::Mover('\\.\DISPLAY3', $x3, 0) | Out-Null
    [Lab]::Aplicar() | Out-Null; Start-Sleep 30
    foreach ($k in 'LabC', 'LabD', 'LabE') {
        $ahora = [Lab]::Sitio([Lab]::Buscar($k))
        Prueba "$k vuelve con su monitor al recolocar las pantallas como estaban" (Cerca $ahora $sitios[$k]) ("$k=" + ($ahora -join ',') + ' esperado ' + ($sitios[$k] -join ','))
    }
} else { Anota 'OMITIDO prueba de monitores: la VM tiene menos de tres pantallas' }

& "$dir\linde.exe" --salir
Anota '--- registro de Linde ---'
Get-Content "$dir\data\linde.log" | ForEach-Object { Anota $_ }
Anota 'FIN'
