#:project ../GersangStation.Shared/GersangStation.Shared.csproj
#:property TargetFramework=net10.0-windows10.0.19041.0
#:property Platform=x64
#:property PublishAot=false
using GersangStation.Shared.GameLaunch;
using GersangStation.Shared.GameWindows.Placement;
using GersangStation.Shared.GameWindows.Switching;
using GersangStation.Shared.MouseConfinement;
using static GersangStation.Shared.GameLaunch.GameProcesses;

static void Check(bool ok, string scenario)
{
    if (!ok) throw new InvalidOperationException(scenario);
    Console.WriteLine($"PASS {scenario}");
}

var installed = Path.Combine(Path.GetTempPath(), "Station slot tests");
var paths = new Dictionary<string, int?>(StringComparer.OrdinalIgnoreCase);
RegisterPath(paths, "", 0);
Check(paths.Count == 0, "empty installation ignored");
RegisterPath(paths, installed, 1);
string expected = GetGameExecutablePath(installed)!;
Check(paths[expected] == 1, "unique path");
RegisterPath(paths, Path.Combine(installed, "."), 2);
RegisterPath(paths, installed.ToUpperInvariant(), 3);
Check(paths.Count == 1 && paths[expected] == null, "ambiguous external paths stay unassigned");

var now = DateTimeOffset.Now;
var game = new GameProcess(1, now, expected);
Check(MatchesLaunch(game, expected, now), "matching game");
Check(!MatchesLaunch(game with { StartedAt = now.AddSeconds(-2) }, expected, now), "game predating request excluded");
Check(!MatchesLaunch(game with { Path = expected + ".other" }, expected, now), "different installation excluded");
Check(MatchesLaunch(game with { Path = null }, expected, now), "WinUI fallback for unavailable path");
var sessions = new[] { (Slot: 1, Pid: 100), (Slot: 2, Pid: 200) };
bool CanAdd(int slot, int pid) => CanAssign(sessions, slot, pid, s => s.Slot, s => s.Pid);
Check(!CanAdd(1, 300), "global slot already assigned");
Check(!CanAdd(3, 200), "PID already tracked");
Check(CanAdd(3, 300), "available third slot");
Check(IsProcessAlive(Environment.ProcessId), "live process");
Check(!IsProcessAlive(Environment.ProcessId, DateTimeOffset.UnixEpoch), "reused PID with different creation time");
Check(!IsProcessAlive(Environment.ProcessId, DateTimeOffset.UnixEpoch, installed), "game PID creation mismatch takes priority");
Check(!MatchesGameFallback("Other", null, installed), "unknown creation time and different process name");
Check(!MatchesGameFallback("Gersang", GetGameExecutablePath(installed + "2"), installed),
    "unknown creation time and different installation");
Check(!MatchesGameFallback(null, expected + ".other", installed), "path mismatch alone releases slot");
Check(MatchesGameFallback("GERSANG", expected.ToUpperInvariant(), installed), "matching fallback ignores case");
Check(MatchesGameFallback("Gersang", null, installed) && MatchesGameFallback(null, expected, installed) &&
    MatchesGameFallback(null, null, installed), "unreadable game details alone do not release slot");
Check(CheckLaunchPath(installed, [-1, -2, -3]) == GameLaunchBlock.ProcessLimit, "unmapped processes count toward limit");

var cycle = WindowSwitchSettings.Default;
Check(cycle.IsValid() && cycle.Mode == WindowSwitchMode.Cycle &&
    cycle.GetBindings() is [{ ClientIndex: null, Hotkey: { Modifiers: WindowSwitchModifiers.Alt, Key: 0xC0 } }] &&
    WindowSwitchSettings.GetDefaultMethod(cycle.Mode) == GameWindowSwitchMethod.AttachedInput, "cycle shortcut and method");
var direct = cycle with { Mode = WindowSwitchMode.Direct };
Check(direct.IsValid() && direct.GetBindings().SequenceEqual(Enumerable.Range(0, 3)
    .Select(i => new WindowSwitchBinding(new(WindowSwitchModifiers.Alt, '3' + i), i))) &&
    WindowSwitchSettings.GetDefaultMethod(direct.Mode) == GameWindowSwitchMethod.WindowHotkey, "direct slot shortcuts and method");
Check(!direct.WithHotkey(1, direct.Client1Hotkey).IsValid() && (cycle with { ExcludedClientsMask = 6 }).IsValid() &&
    !(cycle with { ExcludedClientsMask = 7 }).IsValid(), "duplicate direct shortcuts and full cycle exclusion rejected");

var capture = new WindowSwitchHotkeyCapture();
const WindowSwitchModifiers none = WindowSwitchModifiers.None;
const WindowSwitchModifiers ctrl = WindowSwitchModifiers.Control;
Check(!capture.Update(true, ctrl, ['X']) && capture.Candidate is null, "ignore keys held when shortcut editor opens");
capture.Update(true, none, []);
Check(capture.Update(true, ctrl, ['X']) && capture.Candidate == new WindowSwitchHotkey(ctrl, 'X'),
    "capture one shortcut");
capture.Update(true, none, ['X']);
capture.Update(true, none, []);
Check(!capture.HasNewCombination && capture.Candidate == new WindowSwitchHotkey(ctrl, 'X'),
    "modifier released first keeps shortcut");
capture.Update(false, ctrl, ['Y']);
capture.Update(true, ctrl, ['Y']);
Check(capture.Candidate == new WindowSwitchHotkey(ctrl, 'X'), "ignore background keys until released on focus return");
capture.Update(true, none, []);
capture.Update(true, ctrl, ['Y', 'Z']);
Check(capture.HasNewCombination && capture.Candidate is null && capture.Error != null, "reject simultaneous main keys");
capture.Update(true, ctrl, ['Y']);
Check(capture.Candidate == new WindowSwitchHotkey(ctrl, 'Y') && capture.Error == null, "replace invalid shortcut");
Check(!new WindowSwitchHotkey(none, 'P').IsValid &&
    !new WindowSwitchHotkey(WindowSwitchModifiers.Windows, 'P').IsValid &&
    !new WindowSwitchHotkey(ctrl, 0x7B).IsValid &&
    !new WindowSwitchHotkey(WindowSwitchModifiers.Alt, 0x73).IsValid &&
    !new WindowSwitchHotkey(ctrl | WindowSwitchModifiers.Alt, 0x2E).IsValid, "reject reserved shortcuts");
Check(Enumerable.Range(0, 7).All(mask => (cycle with { ExcludedClientsMask = mask }).IsValid()) &&
    !(cycle with { ExcludedClientsMask = -1 }).IsValid(), "cycle allows any zero to two excluded clients");

var idle = LaunchButtonState.Resolve(false, false, true);
Check(idle.Enabled && !idle.Busy && !idle.Running, "idle button");
var pending = LaunchButtonState.Resolve(true, false, false);
Check(pending.Enabled && pending.Busy && pending.ToolTip == "게임 실행 취소", "pending button cancels");
Check(!LaunchButtonState.Resolve(false, false, false).Enabled, "another pending request blocks start");
var running = LaunchButtonState.Resolve(true, true, true);
Check(running.Running && !running.Busy && !running.Enabled, "running has priority over pending");
Check(!LaunchButtonState.Resolve(true, false, true, true).Enabled, "maintenance prevents clicks");

using var manager = new GameSessionManager<int>();
var first = new GameLaunchAttempt<int>(1, 0, "alice", installed);
bool Reserve(GameLaunchAttempt<int> a) => manager.TryBeginStart(a.Server, a.ClientIndex, a.InstallPath, a.AccountId, a);
Check(Reserve(first) && Reserve(first) && first.Phase == GameLaunchPhase.Starting, "same attempt is idempotent");
var original = manager.GetSession(new(1, 0), "alice")!;
Check(!Reserve(new(2, 0, "bob", installed)), "reservation locks slot across servers");
Check(!Reserve(new(1, 0, "bob", installed)), "another attempt cannot replace owner");
Check(!Reserve(new(2, 1, "ALICE", installed)), "duplicate account across servers");
manager.CancelStart(1, 0, "cancel before handoff", first);
Check(first.Token.IsCancellationRequested && manager.ActiveClientCount == 0, "release before dispatch");
var next = new GameLaunchAttempt<int>(1, 0, "bob", installed);
Check(Reserve(next), "reuse released slot");
manager.CancelStart(1, 0, "stale callback", first);
manager.RemoveSession(original, "stale cleanup");
Check(!manager.PromoteSessionToRunning(original, 101, now) && manager.ActiveClientCount == 1, "old callbacks ignored");
var owner = manager.GetSession(new(1, 0), "bob")!;
Check(manager.BeginHandoff(owner, now), "handoff");
next.Cancel();
manager.CancelStart(1, 0, "cancel after handoff", next);
Check(owner.Detached && !Reserve(new(2, 1, "other", installed)), "serialize detached discovery");
int notifications = 0;
manager.StationClientStarted += _ => notifications++;
Check(manager.PromoteSessionToRunning(owner, 101, now) && notifications == 0 &&
    manager.IsAccountActive("bob") && manager.GetRunningClient(0) == null &&
    next.Phase == GameLaunchPhase.Canceled, "late match counts without restoring canceled slot");
Check(manager.ActiveClients is [{ GameProcessId: 101 }] && manager.WindowClients.Count == 0,
    "detached game counts without controlling a window");
var social = new GameLaunchAttempt<int>(2, 0, "", installed);
Check(manager.TryBeginStart(2, 0, installed, null, social, awaitingAccount: true), "reserve before social identity");
var pendingSocial = manager.GetSession(new(2, 0), "")!;
Check(!manager.BindAccount(pendingSocial, "Bob") && manager.BindAccount(pendingSocial, "carol"), "bind verified account once known");
Check(manager.BeginHandoff(pendingSocial, now) && !manager.PromoteSessionToRunning(pendingSocial, 101, now),
    "cannot claim detached PID");
Check(manager.PromoteSessionToRunning(pendingSocial, 102, now) && notifications == 1 &&
    manager.GetRunningClient(0)?.AccountId == "carol" && manager.RunningClientCount == 2, "running attached session");
Check(Reserve(new(1, 1, "dave", installed)) && !Reserve(new(1, 2, "eve", installed)), "three including detached");
Check(manager.ActiveClients.Count == 3 && manager.WindowClients is [{ ClientIndex: 0, GameProcessId: 102 }],
    "reused slot controls only its current game, excluding detached and starting sessions");
var dave = manager.GetSession(new(1, 1), "dave")!;
Check(manager.PromoteSessionToRunning(dave, 103, now) &&
    manager.WindowClients is [{ ClientIndex: 0, GameProcessId: 102 }, { ClientIndex: 1, GameProcessId: 103 }],
    "window clients ordered by global slot across servers");
var placement = GameWindowPlacementSettings.Default;
Check(!placement.IsEnabled && !placement.MoveOnLaunch && placement.AutoMoveClients == 7 &&
    !placement.ShouldMoveOnLaunch(0), "window placement disabled by default");
var enabled = placement with { IsEnabled = true, MoveOnLaunch = true };
for (int mask = 0; mask <= GameWindowPlacementSettings.AllClients; mask++) {
    var selection = enabled with { AutoMoveClients = mask };
    Check(Enumerable.Range(0, 3).All(i => selection.ShouldMoveOnLaunch(i) == ((mask & (1 << i)) != 0)),
        $"automatic window placement mask {mask}");
}
Check(!(enabled with { IsEnabled = false }).ShouldMoveOnLaunch(0) &&
    !(enabled with { MoveOnLaunch = false }).ShouldMoveOnLaunch(0), "both window placement switches required");
var positions = enabled.WithPosition(0, new(-920, 80)).WithPosition(1, new(20, -760));
Check(positions.GetPosition(0).X == -920 && positions.GetPosition(1).Y == -760 &&
    positions.WithPosition(0, default).GetPosition(0) == default &&
    positions.WithPosition(0, default).GetPosition(1) == positions.GetPosition(1), "reset only selected window position");
int launchChecks = 0;
await GameWindowPlacement.MoveOnLaunchAsync(-1, 0, () => { launchChecks++; return false; },
    () => enabled, CancellationToken.None);
Check(launchChecks == 1, "stop waiting for a window when its slot changes");

var mouse = MouseConfinementSettings.Default;
Check(!mouse.IsEnabled && mouse.Clients == 7 && mouse.Offsets == new MouseConfinementOffsets(2, 2, 2, 2),
    "mouse defaults disabled for all three slots with two-pixel insets");
var expansion = new MouseConfinementOffsets(-10, 0, 4, 9);
Check(mouse.Offsets.ReverseSigns() == new MouseConfinementOffsets(-2, -2, -2, -2) &&
    expansion.ReverseSigns() == new MouseConfinementOffsets(10, 0, -4, -9) &&
    expansion.ReverseSigns().ReverseSigns() == expansion, "mouse display expansion and saved insets round-trip");
Check(mouse.GetAllowedProcessIds(manager.WindowClients).SetEquals([102, 103]),
    "mouse excludes detached game sharing a slot");
Check((mouse with { Clients = 2 }).GetAllowedProcessIds(manager.WindowClients).SetEquals([103]) &&
    (mouse with { Clients = 0 }).GetAllowedProcessIds(manager.WindowClients).Count == 0,
    "mouse slot selection and empty selection");
var bounded = new MouseConfinementSettings(true, 10, new(-11, -4, 6, 20)).Normalize();
Check(bounded.Clients == 2 && bounded.Offsets == new MouseConfinementOffsets(-10, -4, 6, 10),
    "mouse mask and signed edge limits");
using var confinement = new MouseConfinementService(new Progress<MouseConfinementDiagnostic>());
confinement.UpdateTargets(bounded, manager.WindowClients);
Check(!confinement.IsEnabled, "target refresh never enables a stopped monitor");
manager.RemoveSession(dave, "exit second slot");
Check(bounded.GetAllowedProcessIds(manager.WindowClients).Count == 0, "mouse releases selected slot on exit");
Check(manager.WindowClients is [{ GameProcessId: 102 }], "other window remains after one slot exits");
manager.RefreshSessions();
Check(manager.WindowClients.Count == 0 && social.Phase == GameLaunchPhase.Exited && manager.RunningClientCount == 0 &&
    !manager.IsAccountActive("bob") && manager.GetRunningClient(0) == null, "exit releases regular and detached sessions");

Check(GameLaunchValidator.FindDuplicateInstallSlot([installed, Path.Combine(installed, "."), ""], 1) == 0,
    "manual slot aliases main installation");
Check(GameLaunchValidator.FindDuplicateInstallSlot([installed, installed + "2", ""], 1) == null,
    "unique manual slot");
Check(GameLaunchValidator.RequiresPatch(34099, 34100) && !GameLaunchValidator.RequiresPatch(34100, 34100)
    && !GameLaunchValidator.RequiresPatch(34101, 34100), "only older installations need a patch");

var order = new List<string>();
async Task<GameLaunchFailure> Validate(bool manual = true, bool installation = true, bool selected = true,
    bool credentials = true, bool patched = true, GameLaunchBlock firstBlock = GameLaunchBlock.None,
    GameLaunchBlock secondBlock = GameLaunchBlock.None, CancellationTokenSource? cancelDuringPatch = null)
{
    order.Clear();
    int probes = 0;
    return await GameLaunchValidator.ValidateAsync(manual,
        () => { order.Add("install"); return Task.FromResult(installation); },
        selected, () => { order.Add("credentials"); return credentials; },
        () => { order.Add("patch"); cancelDuringPatch?.Cancel(); return Task.FromResult(patched); },
        () => { order.Add("path"); return Task.FromResult(probes++ == 0 ? firstBlock : secondBlock); },
        () => { order.Add("sessions"); return GameLaunchFailure.None; },
        cancelDuringPatch?.Token ?? default);
}
Check(await Validate() == GameLaunchFailure.None &&
    order.SequenceEqual(["install", "path", "credentials", "patch", "path", "sessions"]), "manual validation order");
Check(await Validate(manual: false) == GameLaunchFailure.None &&
    order.SequenceEqual(["path", "install", "credentials", "patch", "path", "sessions"]), "managed validation order");
Check(await Validate(installation: false) == GameLaunchFailure.Installation && order.Count == 1, "invalid path stops before login");
Check(await Validate(selected: false) == GameLaunchFailure.AccountMissing && order.Count == 2, "missing account");
Check(await Validate(credentials: false) == GameLaunchFailure.Credentials && !order.Contains("patch"), "missing password");
Check(await Validate(patched: false) == GameLaunchFailure.Patch && order.Last() == "patch", "patch stops launch");
Check(await Validate(firstBlock: GameLaunchBlock.ProcessLimit) == GameLaunchFailure.ProcessLimit &&
    !order.Contains("patch"), "unassigned games prevent login");
Check(await Validate(secondBlock: GameLaunchBlock.PathAlreadyRunning) == GameLaunchFailure.PathAlreadyRunning &&
    !order.Contains("sessions"), "external game appeared during patch check");
using var canceled = new CancellationTokenSource();
try
{
    await Validate(cancelDuringPatch: canceled);
    throw new Exception("canceled validation succeeded");
}
catch (OperationCanceledException) when (canceled.IsCancellationRequested)
{
    Check(order.Last() == "patch", "cancel during patch prevents further checks");
}

using var admission = new GameSessionManager<int>();
var request = new GameLaunchAttempt<int>(1, 0, "Alice", installed);
Check(admission.TryBeginStart(1, 0, installed, "Alice", request) &&
    admission.CheckLaunch(1, "other") == GameLaunchFailure.LaunchInProgress &&
    !admission.TryBeginStart(2, 1, installed, "other"), "reservation rechecks concurrent start");
var reserved = admission.GetSession(new(1, 0), "Alice")!;
admission.PromoteSessionToRunning(reserved, 201, now);
Check(admission.CheckLaunch(0, "bob") == GameLaunchFailure.SlotOccupied, "global slot occupied");
Check(admission.CheckLaunch(1, " ALICE ") == GameLaunchFailure.AccountAlreadyRunning &&
    admission.CheckLaunch(1, "bob") == GameLaunchFailure.None, "duplicate account checked on click");
foreach (int index in new[] { 1, 2 })
{
    string account = "account" + index;
    admission.TryBeginStart(2, index, installed, account);
    admission.PromoteSessionToRunning(admission.GetSession(new(2, index), account)!, 201 + index, now);
}
Check(admission.ActiveClientCount == MaxConcurrentGames && !admission.TryBeginStart(3, 1, installed, "extra"),
    "all three global slots occupied");
