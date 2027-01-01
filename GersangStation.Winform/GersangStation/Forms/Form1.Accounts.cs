using GersangStation.Modules;
using GersangStation.Shared.GersangWebsite;
using GersangStation.Shared.GersangWebsite.AccountSessions;
using GersangStation.Shared.GersangWebsite.Authentication;
using Microsoft.Web.WebView2.Core;
using System.Security.Cryptography;

namespace GersangStation;

public partial class Form1 {
    private AccountBrowser? accountBrowser;
    private Form_Browser? browserWindow;
    private readonly CancellationTokenSource browserLifetime = new();
    private readonly Dictionary<string, string> socialMembers = [];
    private AccountStore accountStore = AccountStore.Empty();
    private bool loadingAccounts;
    private bool accountBusy;
    private const string Unverified = "요청한 계정의 로그인 상태를 확인할 수 없습니다. 잠시 후 다시 시도해주세요.";

    private void InitializeAccountBrowser(CoreWebView2 core) {
        accountBrowser = new AccountBrowser(core);
        core.Settings.IsPasswordAutosaveEnabled = false;
        core.Settings.AreDefaultScriptDialogsEnabled = true;
        core.Navigate(GersangSite.MainIndexUrl);
    }

    private void CloseAccountBrowser(object? sender, FormClosedEventArgs e) {
        if (browserLifetime.IsCancellationRequested) return;
        browserLifetime.Cancel();
        browserWindow?.Close();
        accountBrowser?.Dispose();
        webView_main?.Dispose();
        browserLifetime.Dispose();
    }

    private void RefreshAccounts() {
        var previous = accountStore;
        accountStore = ConfigManager.GetAccounts();
        var ids = accountStore.Items.Select(account => account.Id);
        foreach (string removed in previous.Items.Select(account => account.Id).Except(ids, StringComparer.OrdinalIgnoreCase))
            accountBrowser?.Sessions.Forget(removed);
    }

    private void SetWebActionsEnabled(bool enabled) {
        foreach (Control control in new Control[] {
            button_start_1, button_start_2, button_start_3,
            button_browser_1, button_browser_2, button_browser_3,
            materialComboBox_account_1, materialComboBox_account_2, materialComboBox_account_3,
            radio_preset_1, radio_preset_2, radio_preset_3, radio_preset_4, comboBox_selectServer,
            materialButton_shortcut_1, materialButton_shortcut_2, materialButton_shortcut_3, materialButton_shortcut_4
        }) control.Enabled = enabled;
        toolStripMenuItem_start_1.Enabled = toolStripMenuItem_start_2.Enabled = toolStripMenuItem_start_3.Enabled = enabled;

    }

    private void ShowBrowser(string? url = null) {
        if (accountBrowser == null) return;
        if (browserWindow == null) {
            browserWindow = new Form_Browser(webView_main) { Text = "거상 홈페이지" };
            browserWindow.FormClosed += (_, _) => {
                browserWindow = null;
                if (!browserLifetime.IsCancellationRequested) LoadShortcut();
            };
            browserWindow.Show();
        }
        browserWindow.Enabled = true;
        if (browserWindow.WindowState == FormWindowState.Minimized) browserWindow.WindowState = FormWindowState.Normal;
        browserWindow.Activate();
        if (url != null) webView_main.CoreWebView2.Navigate(url);
    }

    private void AccountAction_Click(object? sender, EventArgs e) {
        if (sender is not MaterialSkin.Controls.MaterialButton button) return;
        int slot = button == button_browser_1 || button == button_start_1 ? 1 :
            button == button_browser_2 || button == button_start_2 ? 2 : 3;
        RunAccountAction(slot, button == button_start_1 || button == button_start_2 || button == button_start_3);
    }

    private async void RunAccountAction(int slot, bool launch) {
        if (accountBrowser == null || browserLifetime.IsCancellationRequested) return;
        if (launch && pendingSlot == slot) {
            if (!gameMonitor!.IsRunning(slot)) launchCancellation?.Cancel();
            return;
        }
        if (accountBusy) return;
        var (id, provider) = SelectedMember(slot);
        if (!launch && id == null && provider == null) {
            CenteredMessageBox.Show(this, "계정을 먼저 선택해주세요.", "계정 미선택");
            return;
        }
        Server server = currentServer;
        string path = launch ? ConfigManager.GetConfig(GameMonitor.PathKey(server) + slot) : "";
        if (launch && (gameMonitor == null || gameMonitor.IsRunning(slot))) return;
        Uri? destination = browserWindow != null && !launch ? accountBrowser.Page : null;
        using var cancellation = launch ? CancellationTokenSource.CreateLinkedTokenSource(browserLifetime.Token) : null;
        CancellationToken token = cancellation?.Token ?? browserLifetime.Token;
        accountBusy = true;
        launchCancellation = cancellation;
        GameSession? session = null;
        pendingSlot = launch ? slot : 0;
        var area = launch ? LogArea.GameLaunch : LogArea.Login;
        string action = launch ? "게임 실행" : "브라우저 로그인";
        Logger.Info(area, $"{slot}클라 {action} 요청 ({server})");
        try {
            RefreshLaunchButtons();
            if (launch) {
                if (!await ValidateLaunchAsync(server, slot, path, id, provider, token)) return;
                session = gameMonitor!.Reserve(server, slot, id, path);
            }
            var purpose = launch ? LoginPurpose.GameLaunch : LoginPurpose.Browser;
            string member = await AuthenticateAsync(accountBrowser, id, provider, purpose, token);
            token.ThrowIfCancellationRequested();
            if (provider != null) socialMembers[provider] = member;
            if (launch) {
                Logger.Info(LogArea.Login, $"게임 실행 계정 확인 완료 ({slot}클라)");
                if (!gameMonitor!.BindAccount(session!, member)) throw new InvalidOperationException("이미 사용 중인 계정입니다.");
                await GameStartAsync(session!, token);
            } else {
                bool restore = destination?.Scheme is "http" or "https" && destination != accountBrowser.Page &&
                    !GersangSite.IsLoginPage(destination) && !GersangSite.IsLogoutPage(destination) &&
                    !GersangSite.IsOtpPage(destination) && !GersangSite.IsPhoneVerificationPage(destination);
                ShowBrowser(restore ? destination!.AbsoluteUri : null);
            }
        } catch (OperationCanceledException) {
            // Canceled launches must not resume after a late WebView callback.
        } catch (Exception ex) {
            if (token.IsCancellationRequested) return;
            Logger.Error(area, $"{slot}클라 {action} 실패 ({ex.GetType().Name}, 0x{ex.HResult:X8})");
            string message = ex switch {
                TimeoutException => "홈페이지 응답 시간이 초과되었습니다. 다시 시도해주세요.",
                CryptographicException => "저장한 비밀번호를 읽을 수 없습니다. 계정 설정에서 다시 저장해주세요.",
                InvalidOperationException => ex.Message,
                _ => "계정 처리 중 오류가 발생했습니다. 다시 시도해주세요."
            };
            CenteredMessageBox.Show(this, message, launch ? "게임 실행 실패" : "홈페이지 로그인 실패",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
        } finally {
            if (session != null) gameMonitor!.Release(session, token.IsCancellationRequested);
            pendingSlot = 0;
            launchCancellation = null;
            accountBusy = false;
            RefreshLaunchButtons();
            Logger.Info(area, $"{slot}클라 {action} 요청 종료");
        }
    }

    private async Task<string> AuthenticateAsync(AccountBrowser browser, string? id, string? provider,
        LoginPurpose purpose, CancellationToken token) {
        var sessions = browser.Sessions;
        LoginDocument Current() => new(browser.DocumentId, browser.Page, browser.DocumentReady);
        var login = new LoginCoordinator(id ?? provider!, purpose, Current);
        var next = await login.StartAsync(() => id == null
            ? sessions.PrepareNewSessionAsync(browser, token)
            : sessions.PrepareAsync(id, browser, token), token.ThrowIfCancellationRequested);
        switch (next) {
            case LoginNextStep.Complete: return (await login.Completion).Account!;
            case LoginNextStep.SubmitCredentials: break;
            default: throw new InvalidOperationException(Unverified);
        }

        var core = webView_main.CoreWebView2;
        var host = new LoginHost(
            Current,
            ObserveAsync, async ct => (await browser.ReadCookiesAsync(ct)).Any(cookie =>
                GersangSite.IsGersangHost(cookie.Domain.TrimStart('.')) && GersangSite.IsMemberIdCookie(cookie.Name) &&
                !string.IsNullOrWhiteSpace(cookie.Value) && (id == null || LoginIdComparer.EqualsForComparison(id, cookie.Value))),
            ct => SiteSession.ReadMainAsync(browser.ReadPageAsync, ct),
            ct => id == null ? SiteSession.ReadMainAsync(browser.ReadPageAsync, ct)
                : sessions.PrepareAsync(login.AccountId, browser, ct), sessions.Apply,
            prompt => SubmitOtpAsync(browser, login, prompt, token),
            message => {
                CenteredMessageBox.Show(this, message, "OTP 인증 실패", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return Task.CompletedTask;
            });
        using var flow = new LoginRequest(login, host, token);
        void Closed(object? sender, FormClosedEventArgs e) => flow.Cancel();
        void ProcessFailed(object? sender, CoreWebView2ProcessFailedEventArgs e) {
            if (e.ProcessFailedKind is CoreWebView2ProcessFailedKind.BrowserProcessExited or CoreWebView2ProcessFailedKind.RenderProcessExited)
                flow.Failed("브라우저가 종료되었습니다. 앱을 다시 시작해주세요.");
        }
        void Loaded(ulong doc) {
            Uri? page = browser.Page;
            Logger.Debug(LogArea.Login, $"로그인 문서 확인 (단계={login.Stage}, 메인={GersangSite.IsGersangMainPage(page)}, OTP={GersangSite.IsOtpPage(page)})");
            if (!GersangSite.IsGersangDomain(page)) return;
            if (GersangSite.IsPhoneVerificationPage(page))
                flow.Failed("거상 홈페이지에서 휴대폰 본인 인증을 완료해주세요.");
            else if (page!.AbsolutePath.EndsWith("/signup.gs", StringComparison.OrdinalIgnoreCase))
                flow.Failed("거상 회원가입이 되어 있지 않은 SNS 계정입니다.");
            else if (GersangSite.IsAccountConversionPage(page))
                core.Navigate(GersangSite.MainIndexUrl);
            else
                flow.DocumentLoaded(doc);
        }
        async Task<SiteSession> ObserveAsync(ulong doc, CancellationToken ct) {
            if (browser.Page?.AbsolutePath != "/member/pw_reset.gs") {
                var observed = await browser.ObserveAsync(doc, ct);
                Logger.Debug(LogArea.Login, $"로그인 상태 확인 ({observed.Status})");
                return observed;
            }

            browser.EnsureDocument(doc, ct);
            await core.ExecuteScriptAsync("""
                (() => {
                    const target = new URL(location.href).searchParams.get('returnUrl');
                    if (target) Array.from(document.links).find(a => a.href.includes(target))?.click();
                })()
                """);
            return new(SiteSessionStatus.Unknown);
        }
        void Alert(object? sender, CoreWebView2ScriptDialogOpeningEventArgs e) {
            if (e.Kind == CoreWebView2ScriptDialogKind.Confirm) {
                var deferral = e.GetDeferral();
                BeginInvoke(() => {
                    try {
                        if (!token.IsCancellationRequested && CenteredMessageBox.Show(this, e.Message, "확인",
                            MessageBoxButtons.YesNo) == DialogResult.Yes) e.Accept();
                    } finally { deferral.Complete(); }
                });
                return;
            }
            string message = e.Message;
            e.Accept();
            // Third-party SNS dialogs do not determine the game account login state.
            var failure = Uri.TryCreate(e.Uri, UriKind.Absolute, out var source) && GersangSite.IsGersangDomain(source)
                ? GersangLoginMessage.Classify(message) : LoginFailureReason.Unknown;
            switch (failure) {
                case LoginFailureReason.InvalidOtp:
                    flow.InvalidOtp(message);
                    break;
                case LoginFailureReason.Unknown:
                    BeginInvoke(() => {
                        if (!token.IsCancellationRequested) CenteredMessageBox.Show(this, message, "홈페이지 안내");
                    });
                    break;
                default:
                    flow.Failed(message);
                    break;
            }
        }

        Form_Browser? socialWindow = null;
        browser.DocumentLoaded += Loaded;
        browser.DocumentChanged += login.OnDocumentChanged;
        browser.Failed += flow.Failed;
        core.ProcessFailed += ProcessFailed;
        core.ScriptDialogOpening += Alert;
        core.Settings.AreDefaultScriptDialogsEnabled = false;
        try {
            ulong doc = browser.DocumentId;
            if (provider != null) {
                ShowBrowser();
                socialWindow = browserWindow!;
                socialWindow.FormClosed += Closed;
                string button = provider switch {
                    "SNS_네이버" => "btn_naver",
                    "SNS_카카오" => "btn_kakao",
                    "SNS_구글" => "btn_google",
                    _ => throw new InvalidOperationException("지원하지 않는 SNS입니다.")
                };
                browser.EnsureDocument(doc, token);
                login.BeginInteractiveLogin(id == null);
                await core.ExecuteScriptAsync($"document.getElementById('{button}').click()");
            } else {
                string password = ConfigManager.GetPassword(id!);
                if (string.IsNullOrWhiteSpace(password)) throw new InvalidOperationException("비밀번호를 다시 설정해주세요.");
                await login.SubmitCredentialsAsync(password, core.ExecuteScriptAsync, () => browser.EnsureDocument(doc, token));
            }

            if (provider == null) flow.Submitted(doc);
            var result = await flow.Completion;
            if (result.Outcome == LoginOutcome.Authenticated)
                Logger.Info(LogArea.Login, "로그인 성공");
            else
                Logger.Warn(LogArea.Login, $"로그인 미완료 ({result.Outcome})");
            return result.Outcome switch {
                LoginOutcome.Authenticated => result.Account!,
                LoginOutcome.TimedOut => throw new TimeoutException(),
                _ => throw new InvalidOperationException(result.Message ?? Unverified)
            };
        } finally {
            browser.DocumentLoaded -= Loaded;
            browser.DocumentChanged -= login.OnDocumentChanged;
            browser.Failed -= flow.Failed;
            if (socialWindow != null) socialWindow.FormClosed -= Closed;
            if (!browserLifetime.IsCancellationRequested) {
                core.ProcessFailed -= ProcessFailed;
                core.ScriptDialogOpening -= Alert;
                core.Settings.AreDefaultScriptDialogsEnabled = true;
            }
        }
    }

    private async Task SubmitOtpAsync(AccountBrowser browser, LoginCoordinator login, OtpPrompt prompt, CancellationToken token) {
        using var lifetime = CancellationTokenSource.CreateLinkedTokenSource(token, prompt.Token);
        string? code = ShowOtpDialog(prompt.IsRetry, lifetime.Token);
        prompt.Token.ThrowIfCancellationRequested();
        if (code == null) throw new OperationCanceledException();
        await login.SubmitOtpAsync(prompt, code, webView_main.CoreWebView2.ExecuteScriptAsync,
            () => browser.EnsureDocument(prompt.NavigationId, token));
    }

    private async Task VerifyLaunchAccountAsync(string id, CancellationToken token) {
        var browser = accountBrowser!;
        var site = await browser.ObserveAsync(browser.DocumentId, token);
        browser.Sessions.Apply(site);
        if (!site.Matches(id) || !GersangSite.IsGersangMainPage(browser.Page))
            throw new InvalidOperationException(Unverified);
    }
}
