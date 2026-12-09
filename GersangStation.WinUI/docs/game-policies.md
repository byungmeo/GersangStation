# WinUI game policies

Applies to WinUI launch, client install/patch/clone, and game-window behavior. Read only the relevant section. WinForms compatibility rules are separate.

## Launch state and limits

- At most 3 clients across all servers; account uniqueness is global and launch buttons represent global slots.
- Mark the slot `Starting` on click; restore `Available` if preconditions fail before game startup.
- In copy-paste mode, buttons 1, 2, and 3 use the main path and the two manual paths in order. External game discovery uses the same mapping. Missing, invalid, or duplicate manual paths point to installation settings. Check the selected installation against the latest server version before launching and use the regular patch settings page when a patch is needed.
- Attempt ownership, completion detection, cancellation races, and OTP lifetime: [game launch lifecycle](game-launch.md).

## Install, patch, and cloning

- Require a fully qualified install path containing `Run.exe`, `Online/Map`, and `Online/vsn.dat` so the local version can be determined.
- Install/patch/clone writes run in the on-demand asInvoker GameMaintenance worker, without elevation or a write-permission probe. Access denial is a failure, not a reason to elevate or change ACLs. Full installation validates an empty target (or download artifacts only) again in the worker; installation cancellation and optional archive cleanup also run there.
- Select clone layout from the local version; station-managed folders use `_CreatedByStation`.
- Sidebar-triggered clone creation and installation settings both create/synchronize clients 2 and 3 in one maintenance request through `MultiClientCreationService`. The triggering launch slot does not limit the destinations. Confirm this two-client scope before sidebar creation; preserve existing per-client settings as usual.
- In link mode, synchronize eligible station-managed clones after applying the main patch. In copy-paste mode, the oldest installed version is the default and upper limit for the patch base. The selected base determines the range applied to valid, stopped installations. The worker checks the selected paths before applying each archive and decompresses each archive once for all targets. Apply the separate version marker archive last. Fail the patch if an archive cannot be applied at any target. For multiple destinations, finish each file beside its destination before replacing the existing file.
- Create directory links as local NTFS junctions, including during patch synchronization. Accept existing junctions and legacy directory symlinks and replace the links without deleting their targets. Keep the existing `_CreatedByStation` destinations. Copy direct `Online` files and link its subdirectories. Preserve existing clone settings in `Assets/Config`, legacy `Online` settings, and `config.ln`; copy only missing settings files. There is no settings-overwrite option.
- Skip top-level `PatchTemp`, `GersangDown`, and `ScreenShots`; preserve real clone screenshots and remove old screenshot links.
- Treat paths as non-symbolic when symbolic support is unavailable. A real directory where a link is required is a conflict, not permission to delete it.
- Unlink a symbolic destination file before replacing it with a copy.
- Successful patch application is not undone by post-patch temporary cleanup failure or a late cancellation during cleanup. Keep the patch result successful and send cleanup diagnostics to the app for silent logging; pre-patch cleanup required for a fresh download remains a blocking step.

## Game-window control

- WinUI mouse confinement, window switching, and game window placement require administrator execution under the WinUI host policy.
- `ClipMouseService` uses the shared engine and applies confinement to the foreground game window when its running client slot is selected. The saved selection defaults to all three slots. The four saved edge offsets apply to all selected slots and default to 2px inward. Engine safety and adapter validation are in the [shared contract](../../GersangStation.Shared/README.md).
- WinUI persists the selected mode and both modes' shortcuts together. First use defaults to 1-key mode with Alt + backtick. The 3-key defaults are Alt + 3, Alt + 4, and Alt + 5 for the corresponding launch slots.
- The 1-key mode can skip minimized windows and up to two configured client slots. Both exclusions are off by default and apply only to cycling. With client slots excluded, the shortcut can also raise a single eligible game window.
- WinUI uses the shared `GameWindowSwitchController`. Developer Tools selects the implementation separately for each shortcut mode. The 1-key mode defaults to Raw Input with `AttachThreadInput`, and the 3-key mode defaults to `WM_SETHOTKEY`. The shortcut editor suspends the active implementation during capture and validation.
