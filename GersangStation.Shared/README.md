# GersangStation.Shared

UI-independent code shared by the Windows 10 1809+ x64 applications. Applies to this library and its host adapters only. It must not depend on either UI project; hosts choose presentation and logging.

## Gersang website

[GersangSite](GersangWebsite/GersangSite.cs) defines official URLs and matches HTTPS hosts and page paths. [GersangLoginScripts](GersangWebsite/Authentication/GersangLoginScripts.cs) builds login and OTP scripts. [GersangLoginMessage](GersangWebsite/Authentication/GersangLoginMessage.cs) classifies site messages. The host validates the current document, runs scripts and handles prompts.

Create a [LoginCoordinator](GersangWebsite/Authentication/LoginCoordinator.cs) per explicit browser or game request. Both hosts call `StartAsync` to prepare the session, then submit credentials only after a confirmed sign-out on an allowed page. The coordinator owns the [LoginAttempt](GersangWebsite/Authentication/LoginAttempt.cs), ignores stale document observations, controls OTP prompts and retries, and completes the request once. Cancellation invalidates pending input. Hosts supply document state, credentials, UI and navigation. Passive observations stay outside this flow.

[LoginFlow](GersangWebsite/Authentication/LoginFlow.cs) follows WinUI's document events. An inconclusive intermediate document returns `Wait` without scheduling a navigation. Only a verified off-main game login with a pending launch requests account preparation. Check request ownership after that await and require the same account on the main page. The flow releases the exact [OTP prompt](GersangWebsite/Authentication/OtpPrompt.cs) after its dialog closes.

[WinForms](../GersangStation.Winform/GersangStation/Modules/LoginRequest.cs) dispatches WebView events to the active request and defers modal dialogs until the callback returns. If submission leaves the same document open, a matching cookie can trigger a fresh main-page check. Login still requires the authenticated page and matching member ID.

### Account sessions

[AccountSessionManager](GersangWebsite/AccountSessions/AccountSessionManager.cs) keeps per-account cookie copies in memory for one browser profile. WinUI and [WinForms](../GersangStation.Winform/GersangStation/Modules/AccountBrowser.cs) supply [IAccountSessionBrowser](GersangWebsite/AccountSessions/IAccountSessionBrowser.cs) adapters for WebView2. Keep the manager on the browser thread and serialize switches. The host supplies document readiness, lifetime cancellation, credential retrieval, dialogs and return navigation.

For interactive sign-in without a known member ID, use `PrepareNewSessionAsync` to leave the previous account without signing it out. Bind the provider to a member only after the official site confirms the ID.

Only save a confirmed login whose member ID matches the live cookies. An unknown result retries the main page once and preserves saved sessions. A confirmed sign-out invalidates the active account. Call `Forget` when removing an account and `Clear` on profile cleanup or disposal.

Run `dotnet run --file tools/AccountSessionChecks.cs` from the repository root to exercise the policies with an in-memory browser. Run `dotnet run --file tools/LoginCoordinatorChecks.cs` for request transitions and `dotnet run --project tools/WinFormsLoginChecks` for WinForms event handling. See the [WinUI browser contract](../GersangStation.WinUI/docs/browser-session.md) for host behavior.

## Game launch

[GameLaunchValidator](GameLaunch/Validation/GameLaunchValidator.cs) orders installation, process, credential, patch and session checks before login. Managed paths are checked for running games before installation validation, manual paths afterwards. Both hosts check the selected installation again after version lookup and capture a fresh process baseline before dispatch. Hosts own credential storage, version retrieval, dialogs and launcher integration. A known newer server version blocks launch. A failed remote lookup requires an explicit choice to continue.

[GameSessionManager](GameLaunch/Sessions/GameSessionManager.cs) owns reservations, running and detached sessions, process attachment, external discovery and exit handling. Each host supplies its server type and configured installation paths. Shared slots use zero-based indices across servers. WinForms converts its one-based numbers at the boundary and binds a verified account after social login.

[GameProcesses](GameLaunch/GameProcesses.cs) enumerates the current Windows session and matches new games against the pre-launch PID set, start time and executable path when available. External processes require a unique configured path. The same PID or client number cannot be assigned twice across servers. An external process has no inferred account. [LaunchButtonState](GameLaunch/LaunchButtonState.cs) keeps the pending button available for cancellation and disables a running slot.

WinUI retains its [launcher lifecycle](../GersangStation.WinUI/docs/game-launch.md). The [WinForms monitor](../GersangStation.Winform/GersangStation/Modules/GameMonitor.cs) waits for a matching game until detection, cancellation, dispatch failure or shutdown. A delayed script callback does not delay attachment or keep the browser busy once the game starts. Canceling releases the reservation and stops request-specific discovery. It cannot stop the external starter. A game first seen after cancellation is eligible for ordinary external discovery without an inferred account. Only the occupied slot is locked by a running game. Both hosts reject a duplicate account on launch, leaving other slots selectable. WinForms also checks the verified social account after login.

Run `dotnet run --file tools/GameLaunchChecks.cs` to check pre-login validation, matching, session ownership, cancellation, exit and button rules.

## Mouse confinement

[MouseConfinementService](MouseConfinement/MouseConfinementService.cs) uses the existing WinUI engine: a low-level mouse hook and a 5ms polling fallback, client-area edge correction, immediate Alt release, re-entry activation, and outside-drag bypass. It never calls `ClipCursor` or changes the game's OS clip ownership.

Create it on a thread with a Windows message loop, pass an asynchronous `IProgress<MouseConfinementDiagnostic>` (for example `Progress<T>`), then call `SetEnabled`. Start/stop, compatibility configuration, and disposal belong to that thread. `SetExternalSuspended` is thread-safe so a background game-window switcher can pause correction immediately.

WinUI applies the selected launch slots through `SetAllowedProcesses` on the owner thread. A null collection allows any game process, and an empty collection allows none. Changing the allowed processes invalidates the cached target. WinForms calls `ConfigureCompatibility` for its optional Alt release and first-window restriction; `ResetFirstWindow` clears that selection. The first-window identity includes HWND and PID. Global toggle hotkey registration and persisted key syntax belong to the WinForms adapter; toggling uses the same shared `SetEnabled` API.

`SetOffsets` applies signed offsets to the four client edges in screen pixels and invalidates the cached target on the owner thread. Positive offsets move edges inward. Negative offsets move edges outward. The engine defaults to 2px per side and limits each setting to −10 through 10px. It limits insets on an axis if they would leave no valid cursor position. WinUI supplies saved offsets.

## Failure contract

- Invalid lifecycle/thread use throws synchronously to the caller.
- A vanished/invisible/minimized/non-game window means no target, not an application failure.
- Failed geometry/cursor reads skip that observation. A failed cursor write is eligible for the next poll, preserving the WinUI behavior.
- Hook installation failure reports a diagnostic and leaves polling available.
- Unexpected managed timer/hook exceptions disable monitoring and report the original exception. The callback boundary does not choose app UI or terminate the process.
- Hook removal failure reports a diagnostic and retains the delegate to prevent native callbacks into collected memory. The stopped callback passes input through; another `Dispose` call retries removal. A persistent failure retains the registration until process exit.
- Diagnostic observers must dispatch asynchronously and must not throw. A synchronous observer failure is written to `Trace` so it cannot escape through native input callbacks.

Both hosts ignore delayed stop diagnostics after monitoring has already restarted. Neither host changes the shared module's failure classification.

## Input safety and validation

Keep hook callbacks nonblocking and pass input through while state is busy. Do not hold the service lock while invoking the next hook or writing cursor position. Revalidate HWND, PID, and service state before correction; release/stop invalidates pending observations. Rearm after outside drags only when dragging ends and the cursor re-enters.

Geometry and cursor reads/writes use a consistent per-monitor-aware DPI context. For engine changes, verify both hosts; for adapter-only changes, verify the affected host. Check the actual loaded binary and client edges at the affected DPI, Alt escape, outside/title-bar dragging, foreground changes, and WinForms hotkeys/first-window mode as applicable. Build success alone does not verify cursor behavior.

## Game windows and placement

[GameWindow](GameWindows/GameWindow.cs) provides window lookup for placement and switching, position reads, and move requests. [GameWindowPlacement](GameWindows/Placement/GameWindowPlacement.cs) waits for the game window on launch and uses the latest [per-client settings](GameWindows/Placement/GameWindowPlacementSettings.cs) to request its position.

## Window switching

[GameWindowSwitchController](GameWindows/Switching/GameWindowSwitchController.cs) uses the host's HWND and Windows message loop. Create and dispose it on the thread that owns the HWND. The host supplies running slots and game PIDs with `SetClients`, selects the method and shortcut bindings with `Configure`, and calls `Tick` on its UI thread while `NeedsTick` is true.

A binding with no client index cycles available windows in slot order once two game windows are available. Direct bindings use zero-based slot indices. `SetSuspended` releases active registrations during shortcut capture. `TryCheckHotkey` probes a proposed shortcut for conflicts.

The window hotkey method registers shortcuts on the game windows with `WM_SETHOTKEY`. For cycling it moves the binding after the main key is released. The attached input method watches Raw Input and temporarily attaches a worker thread to the foreground input queue for activation. Each method handles activation independently.
