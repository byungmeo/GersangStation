# WinForms runtime and packaging

Read only the section relevant to the change. Paths below are relative to `GersangStation.Winform/`.

## Client creation and patching

`GersangStation/Modules/ClientCreator.cs` selects the layout from the local client version.

- Preserve the pre-`34100` layout and the `34100+` layout. Patching across that boundary requires the reinstall guide rather than in-place migration.
- `Online/KeySetting.dat`, `PetSetting.dat`, `AKinteractive.cfg`, and `CombineInfo.txt` are real copies, not shared symbolic files.
- Preserve the `Assets/Config` overwrite choice and report real-directory/link conflicts instead of deleting user data.

## Mouse adapter

`GersangStation/Modules/MouseConfinementController.cs` applies the shared slot selection and edge offsets on the form thread. `ConfigManager` stores `mouse_confinement` as `enabled;clients;left;top;right;bottom`. The second field is a bitmask. Slots 1, 2 and 3 contribute 1, 2 and 4 respectively, so 0 selects no slots and 7 selects all three. Confinement defaults to off. Engine behavior and runtime validation are defined in the [shared contract](../../GersangStation.Shared/README.md).

## Game window switching

`game_window_switch` stores `enabled;mode;game_only;exclude_minimized;excluded_clients`, followed by four `modifiers;virtual_key` pairs (cycle, slots 1–3) and the cycle and direct methods. The feature defaults to off. The mode and method values follow [the shared settings](../../GersangStation.Shared/GameWindows/Switching/WindowSwitchSettings.cs) and [method enum](../../GersangStation.Shared/GameWindows/Switching/WindowSwitchModels.cs).

The [shared switcher](../../GersangStation.Shared/GameWindows/Switching/GameWindowSwitchController.cs) receives assigned running slots from `GameMonitor.WindowClients`. Cycling defaults to Raw Input with AttachThreadInput and direct shortcuts to WM_SETHOTKEY. Only cycling skips minimized windows and up to two excluded slots (bitmask 0–6). The shortcut editor suspends switching until it closes and checks conflicts before saving.

## Game window placement

`game_window_placement` stores `enabled;move_on_launch;clients;x1;y1;x2;y2;x3;y3`. Coordinates are signed screen coordinates for each global slot. The client bitmask uses the same 1, 2 and 4 values as mouse confinement. Both switches default to off.

Only a station launch triggers [automatic placement](../../GersangStation.Shared/GameWindows/Placement/GameWindowPlacement.cs). Manual actions can also target assigned external clients. Recovery resets the saved coordinates to (0, 0) even without a running game. If the game is running, it requests a move to the main form's position.

## Updater

`GersangStationMiniUpdator/UpdateRunner.cs` skips `*.config` and its own running files. Keep that protection.
`MiniUpdaterMaintenance` uses embedded updater resources to repair/update the external `GersangStationMini/Updator` installation; both copies are intentional.
Maintenance is silent, has a 30-second budget and app-exit cancellation, and must not delay startup/shutdown.
Updater behavior changes require its own project version increment. Successful updater runs show a 10-second countdown before closing.

## Release ZIP

From the repository root, in a Visual Studio developer shell:

```powershell
./GersangStation.Winform/scripts/Publish-GersangStationMiniRelease.ps1 `
  -Version <requested-version> -MsBuildPath (Get-Command MSBuild.exe).Source -NoPause
```

The script uses `FolderRelease_win-x64.pubxml`, includes the root license and guide shortcuts, removes shipped app config files, and writes `GersangStation.Winform/Publish/GersangStation_mini_v.<version>.zip`. It replaces staging/output for that version; inspect existing artifacts before reusing a version.

Verify the actual ZIP entries and EXE version, updater files, license/guide files, and absence of shipped app configs. Report the ZIP path, SHA-256, and GitHub upload status separately: this script only packages locally.
Tag and legacy update compatibility rules are in the [manifest contract](winforms-manifest-design.md).
