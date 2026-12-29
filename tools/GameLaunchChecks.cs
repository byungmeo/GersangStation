#:project ../GersangStation.Shared/GersangStation.Shared.csproj
#:property TargetFramework=net10.0-windows10.0.19041.0
#:property Platform=x64
#:property PublishAot=false
using GersangStation.Shared.GameLaunch;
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
var social = new GameLaunchAttempt<int>(2, 0, "", installed);
Check(manager.TryBeginStart(2, 0, installed, null, social, awaitingAccount: true), "reserve before social identity");
var pendingSocial = manager.GetSession(new(2, 0), "")!;
Check(!manager.BindAccount(pendingSocial, "Bob") && manager.BindAccount(pendingSocial, "carol"), "bind verified account once known");
Check(manager.BeginHandoff(pendingSocial, now) && !manager.PromoteSessionToRunning(pendingSocial, 101, now),
    "cannot claim detached PID");
Check(manager.PromoteSessionToRunning(pendingSocial, 102, now) && notifications == 1 &&
    manager.GetRunningClient(0)?.AccountId == "carol" && manager.RunningClientCount == 2, "running attached session");
Check(Reserve(new(1, 1, "dave", installed)) && !Reserve(new(1, 2, "eve", installed)), "three including detached");
manager.RefreshSessions();
Check(social.Phase == GameLaunchPhase.Exited && manager.RunningClientCount == 0 &&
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
