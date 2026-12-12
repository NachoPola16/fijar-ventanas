# Restoring a whole desktop layout

Version 1.2.0 recovers window positions when the same monitors return, for pinned windows or (opt-in) for every window, and can save a layout from the tray menu and restore it after a restart. Version 1.3.0 puts a window back where it was, and on the desktop it was on, when its app opens it again. Version 1.4.0 adds releases on tags and updates from inside the app.

| Still to do | How to tell it works |
| --- | --- |
| **Check on real monitors**: mixed DPI, a remote session with another resolution and the physical cables. Sleep and wake, unplug and replug, minimized windows and positions kept per monitor arrangement are already checked (see below). | A transient single-screen state never overwrites the two-screen positions. |
| **Try placing windows as apps reopen** in real use: an app that reopens several windows by itself (VS Code, Firefox) should get each one back in its own place and on its own desktop, asking before an ambiguous match. | Reboot, open apps in another order, two windows of one app on different desktops. |
| **Preview and per-app exclusions** for the saved layout. | A window deliberately left out stays where it is. |

## What is already checked

- `linde\pruebas.ps1` keeps positions apart for each monitor arrangement: a transient one-screen state does not overwrite the two-screen positions.
- `linde\pruebas-vm.ps1` runs the real `linde.exe` in the winlab Windows VM with simulated display sleep and wake: a window moved while the screens are off goes back, one minimized by something else comes back, and one the user minimized stays minimized. Passed on 11 December 2026.
- The same script, in a VM with a Virtual Display Driver (two extra 800x600 monitors), unplugs and replugs them with `DisplaySwitch /internal` and `/extend` after 40 s on one screen: all three windows end where they were on the full arrangement. Without Linde, Windows alone also puts the windows back for an arrangement it already knows, so this test guards against Linde breaking that rather than proving it fixes it. The VM's own display offers a single 1280x800 mode.
- Not possible there: mixed DPI and a remote session. Those stay on the table above and need the physical setup.

- Monitors are recognised by model (the EDID manufacturer and product) and resolution, not by where Windows puts them. Each saved position remembers its monitor and the corner of that monitor, so the same screens in another arrangement still get their windows back (unit tests in `pruebas.ps1`; the VM with two identical virtual monitors tells them apart as `#1` and `#2`). Two identical monitors are told apart by their order from the left: swapping them swaps their windows. Layouts saved by earlier versions are still used when no saved layout matches the new signature.
- In the VM, Windows itself already moves windows with their monitors when the arrangement changes, so that test guards against regressions; the translation is proved by the unit tests.
- The saved layout remembers each window's virtual desktop, and the tests cover the matching an app reopening a window uses: each saved place goes to one window only, so two windows of the same program opened at once take different places, and a layout saved by an earlier version (no desktop) still moves windows without touching their desktops.
- The update path is covered without the network (`pruebas.ps1`): version comparison, a manifest that is too big, names another file, carries a bad hash or size or a version that is not newer is refused, a download with a wrong size or hash is deleted instead of run, an installer changed after the download is not launched, the uninstall key tells an installed copy from a folder, and a failed check only leaves a reason. `release.yml` refuses a tag that does not match the version compiled into the resident.

## Smaller pending items

- The panel is Spanish only.
- Error message boxes still use the standard Windows style.
- Check the first in-app update between two real releases (1.4.0 to the next), including the silent restart of the resident.

## When to switch

Keep the existing layout manager active during development. Test automatic recovery with only one layout manager at a time. Once the three milestones pass in a VM, try Linde on the physical monitor setup with the other manager paused. Repeat sleep/wake, monitor disconnection and a remote session. Retire the other manager only after the hardware trial passes and a saved layout can be restored after sign-in. If the trial fails, turn off automatic layout recovery in Linde and resume the previous manager.

The first milestone is the smallest independent improvement. Automatic recovery needs more work because Windows can report several temporary monitor arrangements during one reconnect. The scope is restoring application windows. Browser shortcuts, taskbar positioning and relaunching closed applications are separate features. [PersistentWindows feature reference](https://github.com/kangyu-california/PersistentWindows#key-features)
