# Restoring a whole desktop layout

Linde currently remembers **which windows to pin** across restarts. It also keeps the current positions of pinned windows in memory and reapplies them when the same display arrangement returns. The next goal is to recover ordinary application windows after a display disconnect, a remote session or a restart.

| Milestone | What to build | How to tell it works |
| --- | --- | --- |
| **1. Save and restore a layout on demand** | Add **Save layout**, **Preview** and **Restore** to the panel. Capture eligible top-level app windows, including unpinned ones. Store monitor identity, DPI, work area, normal placement, maximized state and virtual desktop in a separate, atomically written file. | In a clean session, mix ordinary and pinned windows, move and resize them, restart Linde, and restore. Check monitor, size, desktop and maximized state. The focused window keeps the keyboard. Existing pin rules survive. |
| **2. Restore automatically when displays change** | Make automatic layout recovery opt-in. Preserve the last stable layout while displays disconnect or change DPI. Match displays by stable identity, even when their coordinates change. Keep windows reachable while a display is away. Support pause and per-app exclusions. | Test external display unplug/replug, mixed DPI, sleep/wake and a remote session with a different resolution. A transient single-screen state must never overwrite the saved two-screen layout. A window deliberately moved after reconnect must stay where the user put it. |
| **3. Handle app and PC restarts** | Offer per-app placement when a matching window reopens. Match app identity and window class, distinguish multiple windows where possible, and ask before restoring an ambiguous match. Let apps with their own layouts opt out. | Reboot, open apps in a different order, rename a document, open two windows of the same app, and remove a virtual desktop. Confirm the right windows recover their positions and the ambiguous ones wait for a choice. |

## Smaller pending items

- A **Start with Windows** switch in the settings window. Today only the installer sets it.
- The panel is Spanish only.
- Error message boxes still use the standard Windows style.
- Check on the physical monitors: sleep and wake, and a remote session.
- Publish a GitHub release for 1.1.0. Packages currently come from the Actions artifact.

## When to switch

Keep the existing layout manager active during development. Test automatic recovery with only one layout manager at a time. Once the three milestones pass in a VM, try Linde on the physical monitor setup with the other manager paused. Repeat sleep/wake, monitor disconnection and a remote session. Retire the other manager only after the hardware trial passes and a saved layout can be restored after sign-in. If the trial fails, turn off automatic layout recovery in Linde and resume the previous manager.

The first milestone is the smallest independent improvement. Automatic recovery needs more work because Windows can report several temporary monitor arrangements during one reconnect. The scope is restoring application windows. Browser shortcuts, taskbar positioning and relaunching closed applications are separate features. [PersistentWindows feature reference](https://github.com/kangyu-california/PersistentWindows#key-features)
