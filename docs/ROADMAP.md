# Restoring a whole desktop layout

Version 1.2.0 recovers window positions when the same monitors return, for pinned windows or (opt-in) for every window, and can save a layout from the tray menu and restore it after a restart.

| Still to do | How to tell it works |
| --- | --- |
| **Check on real monitors**: unplug and replug, mixed DPI, sleep and wake, and a remote session with another resolution. | A transient single-screen state never overwrites the two-screen positions. |
| **Match monitors by identity**, not only by their geometry. | Positions survive when Windows gives the same screens other coordinates. |
| **Place a window when its app reopens**, per app, asking before an ambiguous match. | Reboot, open apps in another order, two windows of one app. |
| **Preview and per-app exclusions** for the saved layout. | A window deliberately left out stays where it is. |

## Smaller pending items

- A **Start with Windows** switch in the settings window. Today only the installer sets it.
- The panel is Spanish only.
- Error message boxes still use the standard Windows style.
- Publish a GitHub release for 1.1.0. Packages currently come from the Actions artifact.

## When to switch

Keep the existing layout manager active during development. Test automatic recovery with only one layout manager at a time. Once the three milestones pass in a VM, try Linde on the physical monitor setup with the other manager paused. Repeat sleep/wake, monitor disconnection and a remote session. Retire the other manager only after the hardware trial passes and a saved layout can be restored after sign-in. If the trial fails, turn off automatic layout recovery in Linde and resume the previous manager.

The first milestone is the smallest independent improvement. Automatic recovery needs more work because Windows can report several temporary monitor arrangements during one reconnect. The scope is restoring application windows. Browser shortcuts, taskbar positioning and relaunching closed applications are separate features. [PersistentWindows feature reference](https://github.com/kangyu-california/PersistentWindows#key-features)
