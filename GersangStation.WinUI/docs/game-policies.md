# WinUI game policies

Applies to WinUI launch, client install/patch/clone, and game-window behavior. Read only the relevant section. WinForms compatibility rules are separate.

## Launch state and limits

- At most 3 clients across all servers; account uniqueness is global and launch buttons represent global slots.
- Mark the slot `Starting` on click; restore `Available` if preconditions fail before game startup.
- Attempt ownership, completion detection, cancellation races, and OTP lifetime: [game launch lifecycle](game-launch.md).

## Install, patch, and cloning

- Require a fully qualified install path containing `Run.exe`, `Online/Map`, and `Online/vsn.dat` so the local version can be determined.
- Install/patch/clone writes run in the on-demand asInvoker GameMaintenance worker, without elevation or a write-permission probe. Access denial is a failure, not a reason to elevate or change ACLs. Full installation validates an empty target (or download artifacts only) again in the worker; installation cancellation and optional archive cleanup also run there.
- Select clone layout from the local version; station-managed folders use `_CreatedByStation`.
- Sidebar-triggered clone creation and installation settings both create/synchronize clients 2 and 3 in one maintenance request through `MultiClientCreationService`. The triggering launch slot does not limit the destinations. Confirm this two-client scope before sidebar creation; preserve existing per-client settings as usual.
- Patch every already-created clone automatically, using the same server/path validation as the installation page. Capture eligible fixed clone paths before patch writes; do not create missing or invalid clones during patching.
- Create directory links as local NTFS junctions, including during patch synchronization. Accept existing junctions and legacy directory symlinks and replace the links without deleting their targets. Keep the existing `_CreatedByStation` destinations. Copy direct `Online` files and link its subdirectories. Preserve existing clone settings in `Assets/Config`, legacy `Online` settings, and `config.ln`; copy only missing settings files. There is no settings-overwrite option.
- Skip top-level `PatchTemp`, `GersangDown`, and `ScreenShots`; preserve real clone screenshots and remove old screenshot links.
- Treat paths as non-symbolic when symbolic support is unavailable. A real directory where a link is required is a conflict, not permission to delete it.
- Unlink a symbolic destination file before replacing it with a copy.
- Successful patch application is not undone by post-patch temporary cleanup failure or a late cancellation during cleanup. Keep the patch result successful and send cleanup diagnostics to the app for silent logging; pre-patch cleanup required for a fresh download remains a blocking step.

## Game-window control

- WinUI mouse confinement and the first window-switch mode currently require administrator execution. This is a host policy, not a shared-engine requirement.
- `ClipMouseService` uses shared defaults and follows the active game window. Engine safety and adapter validation are in the [shared contract](../../GersangStation.Shared/README.md).
- When the feature is enabled and at least two launch slots are running, `WindowSwitchService` registers Alt + backtick with `MOD_NOREPEAT`. It activates the next slot's visible, non-minimized top-level window directly from the `WM_HOTKEY` handler.
- While a tracked game is in the foreground, key-state polling can detect Alt + backtick when the registered message does not arrive. Both paths request activation and confirm the resulting foreground window.
- When Windows rejects direct activation, the service can post `SC_HOTKEY` to the active tracked game, with the next game window as the activation target. The command relies on the game's default system-message handling.
