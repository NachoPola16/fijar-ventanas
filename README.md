# Linde

Previously called Fijar Ventanas.

**Keep a window on the desktops where you use it.** Put your music player on Work and Reading, leave it off Games, and keep the browser in front on Work even after clicking the player on Reading. Linde remembers your pins when you reopen an app and helps pinned windows return to their monitor when your displays wake up.

<p align="center">
  <a href="https://github.com/NachoPola16/fijar-ventanas/actions/workflows/windows.yml"><img alt="Windows package build" src="https://github.com/NachoPola16/fijar-ventanas/actions/workflows/windows.yml/badge.svg"></a>
  <img alt="Platform: Windows 11 x64" src="https://img.shields.io/badge/platform-Windows%2011%20x64-5a6b7a">
</p>

[Install](#install) · [Choose desktops](#choose-desktops) · [Settings](#settings) · [Use with PersistentWindows](#use-with-persistentwindows) · [Troubleshooting](#troubleshooting)

![A sample music player assigned to Work and Reading and excluded from Games](docs/images/panel.png)

## Install

Open the latest successful [Windows packages build](https://github.com/NachoPola16/fijar-ventanas/actions/workflows/windows.yml) on main. Sign in to GitHub to download the **Linde-Windows-x64** artifact, then unzip it. Both packages run the same app.

| Package | Choose it when | How to start |
| --- | --- | --- |
| **Linde-Setup-x64.exe** | You want a Start menu entry and optional automatic startup for your Windows account. | Run the installer, then open **Linde** from Start. |
| **Linde-Portable-x64.zip** | You want the app and its rules together in a folder you can move or back up. | Extract the whole ZIP to a writable folder and open `fijar-ventanas\fijar-ventanas.exe`. Keep `portable.flag` next to it. |

Use one edition at a time. Exit the running copy from the tray before switching editions or uninstalling. The desktop integration targets Windows 11 x64, build 26100 or later, and has been exercised on build 26300.9974. The app uses Windows' built-in .NET Framework. The packages are unsigned.

## Choose desktops

1. Focus the window you want to pin and press **Win+Alt+A**. It initially appears on all desktops. Press the shortcut again on the same window to remove its rule.
2. Open **Linde** from Start, double-click the executable, or click its tray icon. The panel is in Spanish. To pin a window by name, click **Anclar ventana…** and choose it from the list.
3. Select the window, clear **Todos los escritorios**, check the desktops where it belongs, and click **Guardar cambios**. For example, check Work and Reading to make the window follow you between those two. When you visit Games, it stays on the last allowed desktop.
4. To remove an app that is currently closed, select its rule and click **Quitar anclaje**. If several similar windows match, use **Elegir ventana…** to identify the right one.

Desktop selections survive renaming and reordering. If you delete all desktops assigned to a rule, choose a new destination in the panel. Selecting **Todos los escritorios** uses Windows' native per-window pin. The app also imports existing native per-window pins.

Rules survive a restart and are reapplied when the matching window appears. Enable startup at sign-in to make this automatic. Monitor positions and the order of overlapping windows are kept in memory for the current session.

## Settings

Click **Ajustes…** in the panel or in the tray menu. All three behaviours are on by default, and changes apply when you click **Guardar cambios**.

| Setting | When it is off |
| --- | --- |
| **Activar Win + Alt + A** | The shortcut does nothing, including an external mapping to `pin-ventana.exe`. You can still pin from the panel. |
| **Recordar el orden de las ventanas por escritorio** | Linde leaves the front-to-back order to Windows when you switch desktops. |
| **Recuperar la posición al reconectar pantallas** | Linde does not move pinned windows after a display or unlock event. |

## Use with PersistentWindows

Linde can run on its own. If you already rely on PersistentWindows to recover your general layout after docking, sleep or a monitor disconnect, **keep both running**. Linde manages desktop membership and ordering for pinned windows. PersistentWindows also covers your other windows.

The [layout recovery roadmap](docs/ROADMAP.md) covers saving all application windows, automatic recovery on monitor reconnect, and the tests to pass before switching to Linde alone.

Start with the defaults. Try a display sleep/wake cycle with one pinned window and one ordinary window. If both tools repeatedly reposition the same pinned app, add its executable to PersistentWindows' `-ignore_process` option. The exclusion affects **every window of that process**, including other windows of a browser or editor. The separate `-no_inherit_process` option controls layout inheritance for newly opened windows. [PersistentWindows command-line reference](https://github.com/kangyu-california/PersistentWindows/blob/master/Help.md)

## Troubleshooting

- **I cannot find the panel.** Open Linde from Start or run the executable again. Sign-in starts it quietly. The tray icon may be under Windows' **Show hidden icons** arrow. Closing the panel keeps the resident running. **Salir** in its tray menu exits it.
- **The shortcut does nothing.** Check that the resident is running, try with an ordinary window such as Notepad, then look for a shortcut conflict in the log. The app provides Win+Alt+A itself. If you use an existing PowerToys Keyboard Manager mapping, point it at the packaged `pin-ventana\pin-ventana.exe`.
- **A desktop disappeared.** Choose an existing desktop in the panel. A large Windows update can also change the undocumented shell interfaces the app uses. Include the Windows build from `winver` when reporting issues.
- **A window moved after wake.** The final restore pass runs about 20 seconds after the display event. Compare its final placement with other window managers enabled. To exercise the restore sequence, run `fijar-ventanas.exe --simular apagar` followed by `fijar-ventanas.exe --simular encender`.

## Local data and privacy

| Edition | Rules | Diagnostic log |
| --- | --- | --- |
| Installed | `%LOCALAPPDATA%\fijar-ventanas\anclajes.xml` | `%TEMP%\fijar-ventanas.log` |
| Portable | `data\anclajes.xml` beside the resident executable | `data\fijar-ventanas.log` beside the resident executable |

Settings are saved as `ajustes.xml` next to the rules. The app works locally. Rules contain window titles, executable paths or app identifiers, and desktop identifiers. The diagnostic log can contain window titles and monitor coordinates. Review excerpts before sharing them. After using the portable edition, its data folder travels with your copy. To transfer your rules between editions, exit the resident, back up the destination file, then copy `anclajes.xml` to the destination rules folder.

## Build and test

On 64-bit Windows, run these commands from the repository root in PowerShell. Use an interactive Windows 11 session for the window tests.

```powershell
.\fijar-ventanas\build.ps1
.\fijar-ventanas\pruebas.ps1
.\package.ps1
```

In a disposable interactive session, run `.\fijar-ventanas\pruebas.ps1 -Escritorios` to test desktop switching and window order. This option creates temporary desktops and switches between them. The default tests leave the active desktop in place.

The build script uses the .NET Framework C# compiler included with Windows. Packaging also requires Inno Setup with x64 OS architecture support. Use `-InnoSetupCompiler` to pass the path to `ISCC.exe` if it is outside the standard locations. Both distributables are written to `dist\`.

For scripting, `fijar-ventanas.exe --panel` opens the panel, `--bandeja` starts the resident quietly, and `--salir` closes the resident. Run `pin-ventana.exe --estado "window title"` to query a window by title. Exit code 10 means pinned and 11 means unpinned.
