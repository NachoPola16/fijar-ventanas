# Linde

Previously called Fijar Ventanas. Installing 1.2.0 or later over it keeps your pins.

**Keep a window on the desktops where you use it.** Put your music player on Work and Reading, leave it off Games, and keep the browser in front on Work even after clicking the player on Reading. Linde remembers your pins when you reopen an app and helps pinned windows return to their monitor when your displays wake up.

<p align="center">
  <a href="https://github.com/NachoPola16/linde/actions/workflows/windows.yml"><img alt="Windows package build" src="https://github.com/NachoPola16/linde/actions/workflows/windows.yml/badge.svg"></a>
  <img alt="Platform: Windows 11 x64" src="https://img.shields.io/badge/platform-Windows%2011%20x64-5a6b7a">
</p>

[Install](#install) · [Choose desktops](#choose-desktops) · [Settings](#settings) · [Updates](#updates) · [Use with PersistentWindows](#use-with-persistentwindows) · [Troubleshooting](#troubleshooting)

![A sample music player assigned to Work and Reading and excluded from Games](docs/images/panel.png)

## Install

Open the [latest release](https://github.com/NachoPola16/linde/releases/latest) and download **Linde-Setup-x64.exe** or **Linde-Portable-x64.zip**. Both packages run the same app. Builds that have not been released yet are on the [Windows packages build](https://github.com/NachoPola16/linde/actions/workflows/windows.yml) of main: sign in to GitHub to download the **Linde-Windows-x64** artifact, then unzip it.

| Package | Choose it when | How to start |
| --- | --- | --- |
| **Linde-Setup-x64.exe** | You want a Start menu entry and optional automatic startup for your Windows account. | Run the installer, then open **Linde** from Start. |
| **Linde-Portable-x64.zip** | You want the app and its rules together in a folder you can move or back up. | Extract the whole ZIP to a writable folder and open `linde\linde.exe`. Keep `portable.flag` next to it. |

Use one edition at a time. Exit the running copy from the tray before switching editions or uninstalling. The desktop integration targets Windows 11 x64, build 26100 or later, and has been exercised on build 26300.9974. The app uses Windows' built-in .NET Framework. The packages are unsigned.

## Choose desktops

1. Focus the window you want to pin and press **Win+Alt+A**. It initially appears on all desktops. Press the shortcut again on the same window to remove its rule.
2. Open **Linde** from Start, double-click the executable, or click its tray icon. The panel is in Spanish. To pin a window by name, click **Anclar ventana…** and choose it from the list.
3. Select the window, clear **Todos los escritorios**, check the desktops where it belongs, and click **Guardar cambios**. For example, check Work and Reading to make the window follow you between those two. When you visit Games, it stays on the last allowed desktop.
4. To remove an app that is currently closed, select its rule and click **Quitar anclaje**. If several similar windows match, use **Elegir ventana…** to identify the right one.

A window pinned to several desktops stays still while you move between them. With **Ctrl+Win+Left/Right**, Linde sees the shortcut first, so the window is already in place (or already gone) when the other desktop slides in. When you change desktop with the mouse, Task View or a gesture, it reacts a few hundredths of a second later.

A pin belongs to the window, not to its title: it stays on that window while it is open, even across restarts of Linde. After closing and reopening the app, Linde looks for it by title and then by position and size, and asks you to choose with **Elegir ventana…** if it cannot tell.

The list shows each window's current title. Press **F2**, double-click or click **Renombrar…** to give a pin a name of your own; leave the name empty to go back to the title.

Desktop selections survive renaming and reordering of desktops. If you delete all desktops assigned to a rule, choose a new destination in the panel. Selecting **Todos los escritorios** uses Windows' native per-window pin. The app also imports existing native per-window pins.

Rules survive a restart and are reapplied when the matching window appears. Enable startup at sign-in to make this automatic. Window positions and the order of overlapping windows are kept in memory for the current session, one set per group of connected monitors, recognised by model and resolution rather than by where Windows places them.

To keep a layout across restarts, use **Guardar disposición de ventanas** in the tray menu, and **Restaurar disposición guardada** to put the open windows back. It matches each window by program, window class and title, and leaves the ambiguous ones where they are. The saved layout also remembers which virtual desktop each window was on.

With **Colocar las ventanas al abrirse donde estaban** on, a window that an app opens again goes back to its saved place and desktop by itself: it runs the same match, and when several saved places fit, it asks once. Pinned windows keep their pinned desktops.

## Settings

Click **Ajustes…** in the panel or in the tray menu. The first four are on by default (starting with Windows reflects what is set now), and changes apply when you click **Guardar cambios**.

| Setting | When it is off |
| --- | --- |
| **Activar Win + Alt + A** | The shortcut does nothing, including an external mapping to `linde-pin.exe`. You can still pin from the panel. |
| **Recordar el orden de las ventanas por escritorio** | Linde leaves the front-to-back order to Windows when you switch desktops. |
| **Recuperar la posición al reconectar pantallas** | Linde does not move windows after a display or unlock event. |
| **Colocar las ventanas al abrirse donde estaban** | A window opens wherever its app puts it, and only the manual **Restaurar disposición guardada** moves it. |
| **Recuperar también las ventanas sin anclar** (off by default) | Linde only recovers pinned windows. Turn it on to recover every window, and then use it instead of other layout managers. |
| **Iniciar Linde al entrar en Windows** | Linde does not start by itself. It is kept in your user's `Run` key (Task Manager > Startup shows it), and the installer's Startup shortcut counts as on. Turning it off removes both. |

## Updates

Linde checks GitHub once a day, a few seconds after it starts, and now and then when you choose **Buscar actualizaciones…** in the tray menu. When a newer version is published it asks first; **Actualizar** downloads the installer, checks it against the SHA-256 and size that the release announces, runs it silently and starts Linde again. If you choose **Más tarde**, nothing else happens until the next check.

The check is silent when there is nothing new or when it cannot reach GitHub, and the app keeps working offline as usual. A copy installed with the setup updates itself; a portable folder has nothing to install over, so it opens the release page instead, and you replace the folder by hand.

The downloads come only from `github.com/NachoPola16/linde/releases`, over HTTPS. The packages and the update manifest are unsigned: the hash proves the file arrived complete and is the one that release published, and the trust rests on the GitHub account. Read the changes of each version on the release page before updating if you prefer.

## Use with PersistentWindows

Linde can run on its own. If you already rely on PersistentWindows to recover your general layout after docking, sleep or a monitor disconnect, **keep both running**. Linde manages desktop membership and ordering for pinned windows. PersistentWindows also covers your other windows. Leave **Recuperar también las ventanas sin anclar** off while both run, so that only one of them moves each ordinary window.

The [layout recovery roadmap](docs/ROADMAP.md) covers saving all application windows, automatic recovery on monitor reconnect, and the tests to pass before switching to Linde alone.

Start with the defaults. Try a display sleep/wake cycle with one pinned window and one ordinary window. If both tools repeatedly reposition the same pinned app, add its executable to PersistentWindows' `-ignore_process` option. The exclusion affects **every window of that process**, including other windows of a browser or editor. The separate `-no_inherit_process` option controls layout inheritance for newly opened windows. [PersistentWindows command-line reference](https://github.com/kangyu-california/PersistentWindows/blob/master/Help.md)

## Troubleshooting

- **I cannot find the panel.** Open Linde from Start or run the executable again. Sign-in starts it quietly. The tray icon may be under Windows' **Show hidden icons** arrow. Closing the panel keeps the resident running. **Salir** in its tray menu exits it.
- **The shortcut does nothing.** Check that the resident is running, try with an ordinary window such as Notepad, then look for a shortcut conflict in the log. The app provides Win+Alt+A itself. If you use an existing PowerToys Keyboard Manager mapping, point it at the packaged `linde-pin\linde-pin.exe`.
- **A desktop disappeared.** Choose an existing desktop in the panel. A large Windows update can also change the undocumented shell interfaces the app uses. Include the Windows build from `winver` when reporting issues.
- **A window moved after wake.** The final restore pass runs about 20 seconds after the display event. Compare its final placement with other window managers enabled. A pinned window that was minimized while the screens were off is brought back once per recovery; one you minimized yourself stays minimized. The log line `Se minimiza` says which program was in the foreground when something minimized a window. To exercise the restore sequence, run `linde.exe --simular apagar` followed by `linde.exe --simular encender`.

## Local data and privacy

| Edition | Rules | Diagnostic log |
| --- | --- | --- |
| Installed | `%LOCALAPPDATA%\linde\anclajes.xml` | `%TEMP%\linde.log` |
| Portable | `data\anclajes.xml` beside the resident executable | `data\linde.log` beside the resident executable |

Settings are saved as `ajustes.xml` and the saved layout as `disposicion.xml`, next to the rules. The date of the last update check is kept in `actualizaciones.txt` and a downloaded installer lives in the system temporary folder until it runs. The app works locally. Rules contain window titles, executable paths or app identifiers, and desktop identifiers. The diagnostic log can contain window titles and monitor coordinates. Review excerpts before sharing them. After using the portable edition, its data folder travels with your copy. To transfer your rules between editions, exit the resident, back up the destination file, then copy `anclajes.xml` to the destination rules folder.

## Build and test

On 64-bit Windows, run these commands from the repository root in PowerShell. Use an interactive Windows 11 session for the window tests, and stop other layout managers (PersistentWindows, FancyZones) meanwhile: they move the test windows and the position checks fail at random.

```powershell
.\linde\build.ps1
.\linde\pruebas.ps1
.\package.ps1
```

`.\linde\pruebas-vm.ps1` checks display sleep and wake with the real executable inside a throwaway Windows VM; its header says how to run it.

In a disposable interactive session, run `.\linde\pruebas.ps1 -Escritorios` to test desktop switching and window order. This option creates temporary desktops and switches between them. The default tests leave the active desktop in place.

The build script uses the .NET Framework C# compiler included with Windows. Packaging also requires Inno Setup with x64 OS architecture support. Use `-InnoSetupCompiler` to pass the path to `ISCC.exe` if it is outside the standard locations. Both distributables are written to `dist\`.

To publish a version, push a tag such as `v1.4.0`. The release workflow runs `package.ps1`, refuses the tag if it does not match the version compiled into the resident, writes `dist\update.json` (version, file, SHA-256 and size) and creates the GitHub release with the setup, the portable ZIP and that manifest. In-app updates read exactly those files.

For scripting, `linde.exe --panel` opens the panel, `--bandeja` starts the resident quietly, and `--salir` closes the resident. Run `linde-pin.exe --estado "window title"` to query a window by title. Exit code 10 means pinned and 11 means unpinned.
