using GersangStation.Modules;
using MaterialSkin;
using MaterialSkin.Controls;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using Microsoft.Win32;
using Octokit;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.RegularExpressions;
using File = System.IO.File;

namespace GersangStation;

public partial class Form1 : MaterialForm {
    private sealed class ManifestLoadState {
        public bool ReleaseLoaded { get; set; }
        public bool AnnouncementsLoaded { get; set; }
        public bool SponsorsLoaded { get; set; }
    }

    private const int WM_ACTIVATEAPP = 0x001C;
    private const int WM_HOTKEY = 0x0312;
    private const string github_owner = "byungmeo";
    private const string github_repo = "GersangStation";
    protected override void WndProc(ref Message m) {
        if(m.Msg == Program.WM_SHOW_GERSANGSTATION) {
            RestoreFromExternalLaunch();
            return;
        }

        if(m.Msg == WM_HOTKEY && bool.Parse(ConfigManager.GetConfig("use_clip_toggle_hotkey"))) {
            if(m.WParam == (IntPtr)ClipMouse.GetHotKeyId()) {
                if(ClipMouse.isRunning()) {
                    ClipMouse.Stop(false);
                    ConfigManager.SetConfig("use_clip_mouse", false.ToString());
                } else {
                    ClipMouse.Run();
                    ConfigManager.SetConfig("use_clip_mouse", true.ToString());
                }

                if(materialCheckbox_mouseClip != null)
                    materialCheckbox_mouseClip.Checked = bool.Parse(ConfigManager.GetConfig("use_clip_mouse"));
            }
        }

        base.WndProc(ref m);
        if(WindowState == FormWindowState.Minimized && m.Msg == WM_ACTIVATEAPP && m.WParam == IntPtr.Zero) {
            BringToFront();
        }
    }

    private void RestoreFromExternalLaunch() {
        this.Show();
        this.WindowState = FormWindowState.Normal;
        this.Activate();
    }

    public enum Server {
        Main = 0, // 본섭
        Test = 1, // 테섭
        RnD = 2, // 천라
    }

    private Server currentServer = Server.Main;
    private const string url_installStarter = "https://akgersang.xdn.kinxcdn.com//PatchFile/Gersang_Web/GersangStarterSetup.exe"; // 거상 스타터 다운로드 링크
    private const string url_release = $"https://github.com/{github_owner}/{github_repo}/releases/latest"; // 깃허브 릴리즈

    private string? announcementUrl = null;
    private string currentReleaseNotesUrl = url_release;
    private WebView2 webView_main = null!;

    public Form1() {
        InitializeComponent();
        SetWebActionsEnabled(false);
        FormClosed += CloseAccountBrowser;
        Activated += RefreshStartupRegistration;
        materialButton_setting_startup.VisibleChanged += RefreshStartupRegistration;
        linkLabel_announcement.LinkClicked += linkLabel_announcement_LinkClicked;

        // 0x8007139F 문제가 발생하지 않도록 문제 원인인 레지스트리값을 WebView2 로딩 전 삭제
        string registryPath = @"Software\Microsoft\Windows NT\CurrentVersion\AppCompatFlags\Layers";
        try {
            using(RegistryKey? key = Registry.CurrentUser.OpenSubKey(registryPath, true)) {
                if(key != null) {
                    string[] valueNames = key.GetValueNames();

                    Trace.WriteLine("Deleting Webview2 AppCompatFlags...");
                    foreach(string valueName in valueNames) {
                        Trace.WriteLine($"valueName : {valueName}");
                        if(valueName.IndexOf("msedgewebview2.exe", StringComparison.OrdinalIgnoreCase) >= 0) {
                            Trace.WriteLine("Successful Delete Webview2 AppCompatFlags Registry Value!");
                            key.DeleteValue(valueName);
                        }
                    }
                }
            }
        } catch(Exception ex) {
            Trace.WriteLine($"{ex.Message}");
        }

        // Initialize MaterialSkinManager
        var materialSkinManager = MaterialSkinManager.Instance;

        // Set this to false to disable backcolor enforcing on non-materialSkin components
        // This HAS to be set before the AddFormToManage()
        materialSkinManager.EnforceBackcolorOnAllComponents = false;

        // MaterialSkinManager properties
        materialSkinManager.AddFormToManage(this);
        materialSkinManager.Theme = MaterialSkinManager.Themes.LIGHT;
        materialSkinManager.ColorScheme = new ColorScheme(Primary.BlueGrey800, Primary.BlueGrey900, Primary.BlueGrey500, Accent.LightBlue200, TextShade.WHITE);
    }

    private async void Form1_Load(object sender, EventArgs e) {
        Logger.Log("Form1_Load start");
        webView_main = new WebView2() {
            Visible = true,
            Dock = DockStyle.Fill,
        };
        webView_main.CoreWebView2InitializationCompleted += webView_main_CoreWebView2InitializationCompleted;

        var path = Path.Combine(Path.GetTempPath(), $"GersangStation");
        try {
            Logger.Log($"WebView2 UserDataFolder {path}");
            CoreWebView2EnvironmentOptions opt = new() {
                //
            };
            var env = await CoreWebView2Environment.CreateAsync(userDataFolder: path, options: opt);
            await webView_main.EnsureCoreWebView2Async(env);
            await webView_main.CoreWebView2.Profile.ClearBrowsingDataAsync();
            if (IsDisposed) return;
            InitializeAccountBrowser(webView_main.CoreWebView2);
            SetWebActionsEnabled(true);
            LoadComponent();
            Logger.Log("Form1_Load WebView2 initialization success");
        } catch(WebView2RuntimeNotFoundException ex) {
            Logger.Log("Form1_Load WebView2RuntimeNotFoundException", ex);
            DialogResult dr = MessageBox.Show("거상 스테이션 실행을 위해 WebView2 런타임 설치가 필요합니다.\n설치 하시겠습니까? (Microsoft 공식 다운로드 링크 접속)", "런타임 설치 필요", MessageBoxButtons.YesNo, MessageBoxIcon.Information);
            if(dr == DialogResult.Yes) {
                Process.Start(new ProcessStartInfo("https://go.microsoft.com/fwlink/p/?LinkId=2124703") { UseShellExecute = true });
            }
            System.Windows.Forms.Application.Exit();
            return;
        } catch(Exception ex) {
            Logger.Log($"Form1_Load exception. HResult=0x{ex.HResult:X8}, userDataFolder={path}, inner={ex.InnerException?.Message}", ex);
            Logger.Log("Form1_Load 중 예외 발생", ex);
        }
    }

    private void Form1_VisibleChanged(object sender, EventArgs e) {
        if(Visible && !Disposing)
            notifyIcon1.Visible = false;
    }

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr findname);
    private void Form1_Resize(object sender, EventArgs e) {
        Trace.WriteLine("Form Resize! : " + this.WindowState);
        if(this.WindowState == FormWindowState.Normal) {
            notifyIcon1.Visible = false;
            this.Show();
            SetForegroundWindow(this.Handle);
        } else if(this.WindowState == FormWindowState.Maximized) {
            this.WindowState = FormWindowState.Normal;
        }
    }

    #region WebView Event
    private void webView_main_CoreWebView2InitializationCompleted(object? sender, CoreWebView2InitializationCompletedEventArgs e) {
        // EnsureCoreWebView2Async의 결과값이 null이 아니라면 CoreWebView2 초기화가 완료되기 직전 이 이벤트가 발생합니다.

        if(!e.IsSuccess) {
            if(e.InitializationException is DllNotFoundException) {
                Logger.Log($"실행 파일 위치 : {System.Windows.Forms.Application.StartupPath}");
                DialogResult dr = MessageBox.Show("실행 파일의 위치가 잘못되었습니다.\n확인 버튼을 누르면 열리는 홈페이지를 참고해주세요.", "잘못된 실행 파일 위치", MessageBoxButtons.OK, MessageBoxIcon.Error);
                if(dr == DialogResult.OK) {
                    Process.Start(new ProcessStartInfo("https://github.com/byungmeo/GersangStation/discussions/2") { UseShellExecute = true });
                }
            } else if(e.InitializationException is WebView2RuntimeNotFoundException) {
                DialogResult dr = MessageBox.Show("거상 스테이션 실행을 위해 WebView2 런타임 설치가 필요합니다.\n설치 하시겠습니까? (Microsoft 공식 다운로드 링크 접속)", "런타임 설치 필요", MessageBoxButtons.YesNo, MessageBoxIcon.Information);
                if(dr == DialogResult.Yes) {
                    Process.Start(new ProcessStartInfo("https://go.microsoft.com/fwlink/p/?LinkId=2124703") { UseShellExecute = true });
                }
            } else {
                Logger.Log("WebView2 초기화 실패", e.InitializationException);
                Logger.Log($"WebView2 버전 : {webView_main.CoreWebView2?.Environment.BrowserVersionString}");
                DialogResult dr = MessageBox.Show("WebView2 초기화 중 오류 발생하였습니다. 문의해주세요.\n" + e.InitializationException.Message, "WebView2 초기화 실패", MessageBoxButtons.OK, MessageBoxIcon.Error);
                if(dr == DialogResult.OK) {
                    Process.Start(new ProcessStartInfo("https://github.com/byungmeo/GersangStation/discussions/3") { UseShellExecute = true });
                }
            }
            System.Windows.Forms.Application.Exit();
            return;
        }
    }
    #endregion WebView Event

    #region Component Initialize

    private async void LoadComponent() {
        ConfigManager.Validation();
        LoadCheckBox();
        LoadRadioButton();
        LoadAccountComboBox();
        LoadShortcut();
        SetToolTip();
        CheckAccount();
        LoadClipMouse();

#if DEBUG
        linkLabel_announcement.Text = "디버그 모드";
#else
        ManifestLoadState manifestLoadState = await TryLoadManifestAsync();
        if(!manifestLoadState.AnnouncementsLoaded) {
            linkLabel_announcement.Text = "공지사항 로딩 실패";
        }
        if(!manifestLoadState.ReleaseLoaded) {
            try {
                await LoadLegacyGitHubDataAsync(manifestLoadState);
            } catch(Exception ex) {
                Logger.Log("GitHubClient 관련 에러 : ", ex);
            }
        }
#endif
    }

    private void LoadCheckBox() {
        // 메인 탭
        comboBox_selectServer.SelectedIndex = int.Parse(ConfigManager.GetConfig("current_server"));

        // 추가 기능 탭
        materialCheckbox_mouseClip.Checked = bool.Parse(ConfigManager.GetConfig("use_clip_mouse"));
        checkBox_clipDisableHotKey.Checked = bool.Parse(ConfigManager.GetConfig("use_clip_disable_hotkey"));
        checkBox_clipToggleHotKey.Checked = bool.Parse(ConfigManager.GetConfig("use_clip_toggle_hotkey"));
        checkBox_onlyFirstClip.Checked = bool.Parse(ConfigManager.GetConfig("use_clip_only_first"));
    }

    private void LoadRadioButton() {
        byte current_preset = Byte.Parse(ConfigManager.GetConfig("current_preset"));
        switch (current_preset) {
            case 1:
                radio_preset_1.PerformClick();
                break;
            case 2:
                radio_preset_2.PerformClick();
                break;
            case 3:
                radio_preset_3.PerformClick();
                break;
            case 4:
                radio_preset_4.PerformClick();
                break;
            default:
                MessageBox.Show("LoadRadioButton에서 오류 발생");
                break;
        }
    }

    private void LoadAccountComboBox() {
        loadingAccounts = true;
        try { PopulateAccounts(); }
        finally { loadingAccounts = false; }
    }

    private void PopulateAccounts() {
        materialComboBox_account_1.Items.Clear();
        materialComboBox_account_2.Items.Clear();
        materialComboBox_account_3.Items.Clear();

        RefreshAccountIds();

        materialComboBox_account_1.Items.Add("계정 미선택");
        materialComboBox_account_2.Items.Add("계정 미선택");
        materialComboBox_account_3.Items.Add("계정 미선택");

        foreach (var item in accountIds) {
            string id = ConfigManager.GetConfig(item + "_nickname");
            if(id == "") id = item;
            materialComboBox_account_1.Items.Add(id);
            materialComboBox_account_2.Items.Add(id);
            materialComboBox_account_3.Items.Add(id);
        }

        materialComboBox_account_1.Items.Add("SNS_네이버");
        materialComboBox_account_2.Items.Add("SNS_네이버");
        materialComboBox_account_3.Items.Add("SNS_네이버");
        materialComboBox_account_1.Items.Add("SNS_카카오");
        materialComboBox_account_2.Items.Add("SNS_카카오");
        materialComboBox_account_3.Items.Add("SNS_카카오");
        materialComboBox_account_1.Items.Add("SNS_구글");
        materialComboBox_account_2.Items.Add("SNS_구글");
        materialComboBox_account_3.Items.Add("SNS_구글");

        byte current_preset = Byte.Parse(ConfigManager.GetConfig("current_preset"));
        int[] index = Array.ConvertAll(ConfigManager.GetConfig("current_comboBox_index_preset_" + current_preset).Split(';'), s => int.Parse(s));

        try {
            materialComboBox_account_1.SelectedIndex = index[0];
            materialComboBox_account_2.SelectedIndex = index[1];
            materialComboBox_account_3.SelectedIndex = index[2];
        } catch(ArgumentOutOfRangeException) {
            materialComboBox_account_1.SelectedIndex = 0;
            materialComboBox_account_2.SelectedIndex = 0;
            materialComboBox_account_3.SelectedIndex = 0;
        }

        materialComboBox_account_1.Refresh();
        materialComboBox_account_2.Refresh();
        materialComboBox_account_3.Refresh();
    }

    private void LoadShortcut() {
        string[] names = ConfigManager.GetConfig("shortcut_name").Split(';');
        materialButton_shortcut_1.Text = names[0];
        materialButton_shortcut_2.Text = names[1];
        materialButton_shortcut_3.Text = names[2];
        materialButton_shortcut_4.Text = names[3];
    }

    private void SetToolTip() {
        toolTip1.Active = true;
        /**
         * <-- 메인화면 -->
         */
        toolTip1.SetToolTip(button_tray, "트레이에 숨기기");
        toolTip1.SetToolTip(radio_preset_1, "1번 세팅");
        toolTip1.SetToolTip(radio_preset_2, "2번 세팅");
        toolTip1.SetToolTip(radio_preset_3, "3번 세팅");
        toolTip1.SetToolTip(radio_preset_4, "4번 세팅");
        toolTip1.SetToolTip(materialButton_debugging, "작동하는 브라우저 직접 보기");
        toolTip1.SetToolTip(materialComboBox_account_1, "본클라 계정 선택");
        toolTip1.SetToolTip(materialComboBox_account_2, "2클라 계정 선택");
        toolTip1.SetToolTip(materialComboBox_account_3, "3클라 계정 선택");
        toolTip1.SetToolTip(button_browser_1, "본클라 웹페이지 보기");
        toolTip1.SetToolTip(button_browser_2, "2클라 웹페이지 보기");
        toolTip1.SetToolTip(button_browser_3, "3클라 웹페이지 보기");
        toolTip1.SetToolTip(button_start_1, "본클라 게임 실행");
        toolTip1.SetToolTip(button_start_2, "2클라 게임 실행");
        toolTip1.SetToolTip(button_start_3, "3클라 게임 실행");
        string shortcut_1 = ConfigManager.GetConfig("shortcut_1");
        if(shortcut_1 == "")
            shortcut_1 = "링크가 설정되지 않았습니다.";
        string shortcut_2 = ConfigManager.GetConfig("shortcut_2");
        if(shortcut_2 == "")
            shortcut_2 = "링크가 설정되지 않았습니다.";
        string shortcut_3 = ConfigManager.GetConfig("shortcut_3");
        if(shortcut_3 == "")
            shortcut_3 = "링크가 설정되지 않았습니다.";
        string shortcut_4 = ConfigManager.GetConfig("shortcut_4");
        if(shortcut_4 == "")
            shortcut_4 = "링크가 설정되지 않았습니다.";
        toolTip1.SetToolTip(materialButton_shortcut_1, shortcut_1);
        toolTip1.SetToolTip(materialButton_shortcut_2, shortcut_2);
        toolTip1.SetToolTip(materialButton_shortcut_3, shortcut_3);
        toolTip1.SetToolTip(materialButton_shortcut_4, shortcut_4);

        toolTip1.SetToolTip(img_help_clip,
            "창모드 환경에서 마우스 가두기를 하였음에도 마우스 커서가 밖으로 삐져나오는 현상을 개선합니다." +
            "\n\n※ 게임 내 마우스 가두기 기능을 OFF 하시고 사용하셔야 합니다." +
            "\n\n(기본값)F11: 마우스 가두기 ON, OFF\nAlt: 일시적으로 OFF");
    }

    private void CheckAccount() {
        if(materialComboBox_account_1.Items.Count <= 1) {
            DialogResult dr = MessageBox.Show("현재 저장된 계정이 하나도 없습니다.\n계정 설정 화면으로 이동하시겠습니까?", "계정 없음", MessageBoxButtons.OKCancel, MessageBoxIcon.Information);
            if(dr == DialogResult.OK) {
                OpenAccountSettingDialog();
            }
        }
    }

    private void LoadClipMouse() {
        // 단축키 TextBox도 함께 초기화 
        string hotKey = ConfigManager.GetConfig("clip_toggle_hotkey");
        if(hotKey.Contains(',')) {
            string[] comb = hotKey.Split(',');
            string mod = comb[0];
            string key = ((Keys)int.Parse(comb[1])).ToString();
            textBox_clipToggleHotKey.Text = mod + " + " + key;
        } else
            textBox_clipToggleHotKey.Text = ((Keys)int.Parse(hotKey)).ToString();

        ClipMouse.icon = notifyIcon2;
        ClipMouse.MonitoringStopped += () => materialCheckbox_mouseClip.Checked = false;
        FormClosed += (_, _) => {
            ClipMouse.UnregisterHotKey(Handle);
            ClipMouse.Stop(true);
        };
        ClipMouse.RegisterHotKey(this.Handle, hotKey);
    }

    private async Task<ManifestLoadState> TryLoadManifestAsync() {
        ManifestLoadState state = new ManifestLoadState();
        string releaseManifestUrl = GetManifestUrl(
            "winforms_release_manifest_url",
            "winforms_manifest_url");
        string announcementManifestUrl = GetManifestUrl(
            "winforms_announcement_manifest_url",
            "winforms_manifest_url");
        string sponsorsManifestUrl = GetManifestUrl(
            "winforms_sponsors_manifest_url");

        if(!string.IsNullOrWhiteSpace(releaseManifestUrl)) {
            try {
                WinFormsReleaseManifest? manifest = await WinFormsManifestLoader.LoadReleaseAsync(releaseManifestUrl);
                if(manifest != null
                    && string.Equals(manifest.Product, "winforms", StringComparison.OrdinalIgnoreCase)
                    && manifest.Release != null) {
                    state.ReleaseLoaded = ApplyManifestRelease(manifest.Release);
                }
            } catch(Exception ex) {
                Logger.Log("Release manifest 로딩 실패", ex);
            }
        }

        if(!string.IsNullOrWhiteSpace(announcementManifestUrl)) {
            try {
                WinFormsAnnouncementManifest? manifest = await WinFormsManifestLoader.LoadAnnouncementsAsync(announcementManifestUrl);
                if(manifest != null
                    && string.Equals(manifest.Product, "winforms", StringComparison.OrdinalIgnoreCase)
                    && manifest.Announcement != null) {
                    state.AnnouncementsLoaded = ApplyManifestAnnouncement(manifest.Announcement);
                }
            } catch(Exception ex) {
                Logger.Log("Announcement manifest 로딩 실패", ex);
            }
        }

        if(!string.IsNullOrWhiteSpace(sponsorsManifestUrl)) {
            try {
                WinFormsSponsorsManifest? manifest = await WinFormsManifestLoader.LoadSponsorsAsync(sponsorsManifestUrl);
                if(manifest != null
                    && string.Equals(manifest.Product, "winforms", StringComparison.OrdinalIgnoreCase)
                    && manifest.Sponsors?.Items != null
                    && manifest.Sponsors.Items.Count > 0) {
                    state.SponsorsLoaded = ApplyManifestSponsors(manifest.Sponsors.Items);
                }
            } catch(Exception ex) {
                Logger.Log("Sponsors manifest 로딩 실패", ex);
            }
        }

        return state;
    }

    private async Task LoadLegacyGitHubDataAsync(ManifestLoadState manifestLoadState) {
        GitHubClient client = new GitHubClient(new ProductHeaderValue("Byungmeo"));
        if(!manifestLoadState.ReleaseLoaded) {
            IReadOnlyList<Release> releases = await client.Repository.Release.GetAll(github_owner, github_repo);
            CheckProgramUpdate(releases);
        }
    }

    private void CheckProgramUpdate(IReadOnlyList<Release> releases) {
        string versionCurrentText = GetLocalVersionText();
        SetCurrentVersionLabel(versionCurrentText);
        if(!TryParseVersionTag(versionCurrentText, out Version localVersion)) {
            return;
        }

        Release? release = null;
        Version latestGitHubVersion = new Version(0, 0, 0, 0);
        foreach(Release item in releases) {
            if(item.Prerelease || item.Draft) {
                continue;
            }

            if(!TryParseVersionTag(item.TagName, out latestGitHubVersion)) {
                continue;
            }

            release = item;
            break;
        }

        if(release == null) {
            label_version_latest.Text = "최신 버전 : 확인 실패";
            return;
        }

        string versionLatestText = latestGitHubVersion.Revision > 0 ? latestGitHubVersion.ToString(4) : latestGitHubVersion.ToString(3);
        SetLatestVersionLabel(versionLatestText);

        string message = ExtractDialogMessage(release.Body);
        currentReleaseNotesUrl = string.IsNullOrWhiteSpace(release.HtmlUrl) ? url_release : release.HtmlUrl;
        ShowUpdatePrompt(localVersion, latestGitHubVersion, "업데이트 안내", message, currentReleaseNotesUrl, false, null, versionLatestText);
    }

    private bool ApplyManifestRelease(WinFormsManifestRelease release) {
        string versionCurrentText = GetLocalVersionText();
        SetCurrentVersionLabel(versionCurrentText);
        if(!TryParseVersionTag(versionCurrentText, out Version localVersion)) {
            return false;
        }

        if(!TryParseVersionTag(release.Version, out Version latestVersion)) {
            return false;
        }

        string versionLatestText = latestVersion.Revision > 0 ? latestVersion.ToString(4) : latestVersion.ToString(3);
        SetLatestVersionLabel(versionLatestText);

        string title = string.IsNullOrWhiteSpace(release.Title) ? "업데이트 안내" : release.Title.Trim();
        string message = string.IsNullOrWhiteSpace(release.Message) ? "새 버전이 게시되었습니다." : release.Message.Trim();
        string updateUrl = GetUpdateUrl(release);
        string? packageUrl = GetUpdatePackageUrl(release);
        currentReleaseNotesUrl = updateUrl;
        ShowUpdatePrompt(localVersion, latestVersion, title, message, updateUrl, release.IsMandatory, packageUrl, release.Version);
        return true;
    }

    private bool ApplyManifestAnnouncement(WinFormsManifestAnnouncement announcement) {
        if(string.IsNullOrWhiteSpace(announcement.Title) || string.IsNullOrWhiteSpace(announcement.Url)) {
            return false;
        }

        SetAnnouncementLink(announcement.Title.Trim(), announcement.Url.Trim());

        string previousAnnouncementId = ConfigManager.GetConfig("last_seen_announcement_id");
        string previousAnnouncementUrl = ConfigManager.GetConfig("prev_announcement");
        bool alreadySeen = (!string.IsNullOrWhiteSpace(announcement.Id) && previousAnnouncementId == announcement.Id)
            || previousAnnouncementUrl == announcement.Url;

        if(announcement.ShowPopup && !alreadySeen) {
            SaveAnnouncementState(announcement.Id, announcement.Url);

            string popupMessage = $"새로운 공지사항이 게시되었습니다.\n공지제목 : {announcement.Title}";
            popupMessage += "\n확인하시겠습니까?";

            DialogResult dr = MessageBox.Show(popupMessage, "새로운 공지사항", MessageBoxButtons.YesNo, MessageBoxIcon.Information);
            if(dr == DialogResult.Yes) {
                OpenUrl(announcement.Url);
            }
        }

        return true;
    }

    private bool ApplyManifestSponsors(IReadOnlyList<JsonElement> sponsors) {
        if(sponsors.Count == 0) {
            return false;
        }

        List<string> sponsorTexts = new List<string>();
        foreach(JsonElement sponsor in sponsors) {
            string? text = GetSponsorDisplayText(sponsor);
            if(!string.IsNullOrWhiteSpace(text)) {
                sponsorTexts.Add(text);
            }
        }

        sponsorTexts.Sort((left, right) => string.CompareOrdinal(GetSponsorSortKey(right), GetSponsorSortKey(left)));

        foreach(string text in sponsorTexts) {
            materialListBox_sponsor.AddItem(new MaterialListBoxItem(text));
        }
        materialListBox_sponsor.AddItem(new MaterialListBoxItem("감사합니다"));
        return true;
    }

    private static string? GetSponsorDisplayText(JsonElement sponsor) {
        if(sponsor.ValueKind == JsonValueKind.String) {
            string? text = sponsor.GetString();
            return string.IsNullOrWhiteSpace(text) ? null : text.Trim();
        }

        if(sponsor.ValueKind != JsonValueKind.Object) {
            return null;
        }

        string date = sponsor.TryGetProperty("date", out JsonElement dateElement) ? dateElement.GetString()?.Trim() ?? string.Empty : string.Empty;
        string name = sponsor.TryGetProperty("name", out JsonElement nameElement) ? nameElement.GetString()?.Trim() ?? string.Empty : string.Empty;
        string message = sponsor.TryGetProperty("message", out JsonElement messageElement) ? messageElement.GetString()?.Trim() ?? string.Empty : string.Empty;

        if(string.IsNullOrWhiteSpace(date) || string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(message)) {
            return null;
        }

        return $"{date} [{name}] {message}";
    }

    private static string GetSponsorSortKey(string sponsorText) {
        if(string.IsNullOrWhiteSpace(sponsorText)) {
            return string.Empty;
        }

        int firstSpaceIndex = sponsorText.IndexOf(' ');
        if(firstSpaceIndex <= 0) {
            return sponsorText.Trim();
        }

        return sponsorText.Substring(0, firstSpaceIndex).Trim();
    }

    private static string GetLocalVersionText() {
        Version version = Assembly.GetExecutingAssembly().GetName().Version ?? new Version(0, 0, 0, 0);
        return version.Revision > 0 ? version.ToString(4) : version.ToString(3);
    }

    private static bool TryParseVersionTag(string? versionText, out Version version) {
        version = new Version(0, 0, 0, 0);
        if(string.IsNullOrWhiteSpace(versionText)) {
            return false;
        }

        string normalized = versionText.Trim();
        const string winFormsTagPrefix = "winforms-v";
        if(normalized.StartsWith(winFormsTagPrefix, StringComparison.OrdinalIgnoreCase)) {
            normalized = normalized.Substring(winFormsTagPrefix.Length);
        }

        return Version.TryParse(normalized, out version);
    }

    private static string ExtractDialogMessage(string body) {
        if(string.IsNullOrWhiteSpace(body)) {
            return "새 버전이 게시되었습니다.";
        }

        if(body.Contains("<!--DIALOG-->") && body.Contains("<!--END-->")) {
            int start = body.IndexOf("<!--DIALOG-->") + "<!--DIALOG-->".Length;
            int end = body.IndexOf("<!--END-->", start);
            if(end > start) {
                string block = body.Substring(start, end - start).Trim();
                if(!string.IsNullOrWhiteSpace(block)) {
                    return block;
                }
            }
        }

        return body.Trim();
    }

    private void ShowUpdatePrompt(Version localVersion, Version latestVersion, string title, string message, string updateUrl, bool isMandatory, string? packageUrl, string? targetVersion) {
        int versionComparison = localVersion.CompareTo(latestVersion);
        if(versionComparison < 0) {
            Trace.WriteLine("구버전입니다! 업데이트 메시지박스를 출력합니다!");
            bool canAutoUpdate = !string.IsNullOrWhiteSpace(packageUrl) && Uri.IsWellFormedUriString(packageUrl, UriKind.Absolute);

            if(isMandatory) {
                string mandatoryMessage = canAutoUpdate
                    ? message + "\n\n필수 업데이트 버전입니다. 확인을 누르면 자동 업데이트를 시작합니다."
                    : message + "\n\n필수 업데이트 버전입니다. 확인을 누르면 업데이트 페이지로 이동합니다.";
                MessageBox.Show(mandatoryMessage,
                    title, MessageBoxButtons.OK, MessageBoxIcon.Information);
                if(TryStartMiniUpdator(packageUrl, updateUrl, targetVersion, out string? updaterError)) {
                    System.Windows.Forms.Application.Exit();
                    return;
                }

                if(!string.IsNullOrWhiteSpace(updaterError)) {
                    MessageBox.Show("자동 업데이트를 시작하지 못했습니다.\n업데이트 페이지로 이동합니다.\n\n" + updaterError,
                        title, MessageBoxButtons.OK, MessageBoxIcon.Information);
                }

                OpenUrl(updateUrl);
                return;
            }

            string optionalMessage = canAutoUpdate
                ? message + "\n\n업데이트 하시겠습니까? (자동 업데이트 시작)"
                : message + "\n\n업데이트 하시겠습니까? (업데이트 페이지 접속)";
            DialogResult dr = MessageBox.Show(optionalMessage,
                title, MessageBoxButtons.YesNo, MessageBoxIcon.Information);

            if(dr == DialogResult.Yes) {
                if(TryStartMiniUpdator(packageUrl, updateUrl, targetVersion, out string? updaterError)) {
                    System.Windows.Forms.Application.Exit();
                    return;
                }

                if(!string.IsNullOrWhiteSpace(updaterError)) {
                    MessageBox.Show("자동 업데이트를 시작하지 못했습니다.\n업데이트 페이지로 이동합니다.\n\n" + updaterError,
                        title, MessageBoxButtons.OK, MessageBoxIcon.Information);
                }

                OpenUrl(updateUrl);
            }
        } else if(versionComparison > 0) {
            Trace.WriteLine("깃허브에 릴리즈된 버전보다 최신입니다!");
        } else {
            Trace.WriteLine("현재 버전은 최신버전입니다!");
        }
    }

    private static string GetUpdateUrl(WinFormsManifestRelease release) {
        if(!string.IsNullOrWhiteSpace(release.NotesUrl)) {
            return release.NotesUrl;
        }

        if(release.Download != null && !string.IsNullOrWhiteSpace(release.Download.Url)) {
            return release.Download.Url;
        }

        return url_release;
    }

    private static string? GetUpdatePackageUrl(WinFormsManifestRelease release) {
        if(release.Download != null && !string.IsNullOrWhiteSpace(release.Download.Url)) {
            return release.Download.Url.Trim();
        }

        return null;
    }

    private void SetCurrentVersionLabel(string version) {
        label_version_current.Text = $"현재 버전 : {version}";
    }

    private void SetLatestVersionLabel(string version) {
        label_version_latest.Text = $"최신 버전 : {version}";
    }

    private static string GetManifestUrl(string primaryKey, string? fallbackKey = null) {
        string url = ConfigManager.GetConfig(primaryKey);
        if(!string.IsNullOrWhiteSpace(url)) {
            return url;
        }

        if(!string.IsNullOrWhiteSpace(fallbackKey)) {
            return ConfigManager.GetConfig(fallbackKey);
        }

        return string.Empty;
    }

    private void SetAnnouncementLink(string title, string url) {
        announcementUrl = url;
        linkLabel_announcement.Text = title;
        linkLabel_announcement.LinkBehavior = LinkBehavior.HoverUnderline;
    }

    private void SaveAnnouncementState(string? announcementId, string url) {
        if(!string.IsNullOrWhiteSpace(announcementId)) {
            ConfigManager.SetConfig("last_seen_announcement_id", announcementId);
        }

        ConfigManager.SetConfig("prev_announcement", url);
    }

    private static void OpenUrl(string? url) {
        if(string.IsNullOrWhiteSpace(url) || !Uri.IsWellFormedUriString(url, UriKind.Absolute)) {
            return;
        }

        Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
    }

    private static bool TryStartMiniUpdator(string? packageUrl, string? releaseNotesUrl, string? targetVersion, out string? errorMessage) {
        errorMessage = null;

        if(string.IsNullOrWhiteSpace(packageUrl) || !Uri.IsWellFormedUriString(packageUrl, UriKind.Absolute)) {
            return false;
        }

        string updaterPath = Path.Combine(System.Windows.Forms.Application.StartupPath, "Updator", "GersangStationMiniUpdator.exe");

        try {
            ProcessStartInfo startInfo = new() {
                FileName = updaterPath,
                UseShellExecute = false,
                WorkingDirectory = Path.GetDirectoryName(updaterPath) ?? System.Windows.Forms.Application.StartupPath
            };

            startInfo.ArgumentList.Add("--package");
            startInfo.ArgumentList.Add(packageUrl);
            startInfo.ArgumentList.Add("--target-dir");
            startInfo.ArgumentList.Add(System.Windows.Forms.Application.StartupPath);
            startInfo.ArgumentList.Add("--target-exe");
            startInfo.ArgumentList.Add(System.Windows.Forms.Application.ExecutablePath);
            startInfo.ArgumentList.Add("--pid");
            startInfo.ArgumentList.Add(Process.GetCurrentProcess().Id.ToString());
            startInfo.ArgumentList.Add("--restart");
            startInfo.ArgumentList.Add("true");

            if(!string.IsNullOrWhiteSpace(releaseNotesUrl) && Uri.IsWellFormedUriString(releaseNotesUrl, UriKind.Absolute)) {
                startInfo.ArgumentList.Add("--release-url");
                startInfo.ArgumentList.Add(releaseNotesUrl.Trim());
            }

            if(!string.IsNullOrWhiteSpace(targetVersion)) {
                startInfo.ArgumentList.Add("--version");
                startInfo.ArgumentList.Add(targetVersion.Trim());
            }

            MiniUpdaterMaintenance.StartUpdater(startInfo);
            return true;
        } catch(Exception ex) {
            errorMessage = ex.Message;
            Trace.WriteLine(ex);
            return false;
        }
    }
    #endregion Component Initialize

    #region WinForm Component Event
    private void materialButton_setting_Click(object sender, EventArgs e) {
        if (accountBusy) return;
        MaterialButton button = (MaterialButton)sender;
        if(button.Equals(materialButton_setting_account)) {
            OpenAccountSettingDialog();
        } else if(button.Equals(materialButton_setting_client)) {
            OpenClientSettingDialog();
        } else if(button.Equals(materialButton_setting_shortcut)) {
            OpenShortcuttSettingDialog();
        }
    }

    private void radio_preset_CheckedChanged(object sender, EventArgs e) {
        MaterialRadioButton radio = (MaterialRadioButton)sender;
        if(radio.Checked == false) { return; }
        string? value = radio.Tag.ToString();
        if(value == null) {
            MessageBox.Show("RadioButton의 Tag가 Null입니다.");
            return;
        }

        ConfigManager.SetConfig("current_preset", value);
        LoadAccountComboBox();
    }

    private void materialButton_shortcut_Click(object sender, EventArgs e) {
        if (accountBusy) return;
        MaterialButton button = (MaterialButton)sender;
        string? url = ConfigManager.GetConfig("shortcut_" + button.Name.Substring(button.Name.Length - 1, 1));

        if(url == null || url.Equals("")) {
            DialogResult dr = MessageBox.Show("나만의 바로가기 링크가 설정되어 있지 않습니다.\n설정화면으로 이동하시겠습니까?", "바로가기 미설정", MessageBoxButtons.OKCancel, MessageBoxIcon.Information);
            if(dr == DialogResult.OK) { OpenShortcuttSettingDialog(); }
            return;
        }

        if(!Uri.IsWellFormedUriString(url, UriKind.Absolute)) {
            MessageBox.Show("잘못된 링크 형식 입니다. 다시 설정해주세요.");
            return;
        }

        ShowBrowser(url);
    }

    private void materialComboBox_account_SelectedIndexChanged(object sender, EventArgs e) {
        MaterialComboBox comboBox = (MaterialComboBox)sender;

        if (loadingAccounts || comboBox.SelectedIndex < 0) return;

        byte current_preset = Byte.Parse(ConfigManager.GetConfig("current_preset"));
        int[] temp = Array.ConvertAll(ConfigManager.GetConfig("current_comboBox_index_preset_" + current_preset).Split(';'), s => int.Parse(s));

        if(comboBox.Equals(materialComboBox_account_1)) {
            temp[0] = comboBox.SelectedIndex;
        } else if(comboBox.Equals(materialComboBox_account_2)) {
            temp[1] = comboBox.SelectedIndex;
        } else {
            temp[2] = comboBox.SelectedIndex;
        }

        ConfigManager.SetConfig("current_comboBox_index_preset_" + current_preset, string.Join(';', temp));
    }

    private void materialButton_debugging_Click(object sender, EventArgs e) {
        if (!accountBusy) ShowBrowser();
    }

    private void materialButton_patchNote_Click(object sender, EventArgs e) {
        OpenUrl(currentReleaseNotesUrl);
    }

    private void materialButton_blog_Click(object sender, EventArgs e) {
        Process.Start(new ProcessStartInfo("https://blog.naver.com/kog5071/222644960946") { UseShellExecute = true });
    }

    private void materialButton_gitHub_Click(object sender, EventArgs e) {
        Process.Start(new ProcessStartInfo("https://github.com/byungmeo/GersangStation") { UseShellExecute = true });
    }

    private void button_tray_Click(object sender, EventArgs e) {
        notifyIcon1.Visible = true;
        notifyIcon1.BalloonTipTitle = "알림";
        notifyIcon1.BalloonTipText = "프로그램이 트레이로 이동되었습니다.";
        notifyIcon1.ShowBalloonTip(5000);
        this.Hide();
    }

    private void notifyIcon1_DoubleClick(object sender, EventArgs e) {
        this.Show();
    }

    private void linkLabel1_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e) {
        Process.Start(new ProcessStartInfo("https://logomakr.com/app") { UseShellExecute = true });
    }

    private void linkLabel_announcement_LinkClicked(object? sender, LinkLabelLinkClickedEventArgs e) {
        OpenUrl(announcementUrl);
    }

    private void contextMenuStrip_tray_ItemClicked(object sender, ToolStripItemClickedEventArgs e) {
        ToolStripItem item = e.ClickedItem;
        if(item.Equals(toolStripMenuItem_open)) {
            notifyIcon1.Visible = false;
            this.Show();
        } else if(item.Equals(toolStripMenuItem_exit)) {
            System.Windows.Forms.Application.Exit();
        }
    }

    private void toolStripMenuItem_client_DropDownItemClicked(object sender, ToolStripItemClickedEventArgs e) {
        ToolStripMenuItem menuItem = (ToolStripMenuItem)sender;
        ToolStripItem item = e.ClickedItem;

        if(menuItem.Equals(toolStripMenuItem_client_1)) {
            if(item.Equals(toolStripMenuItem_start_1)) { RunAccountAction(1, true); }
        } else if(menuItem.Equals(toolStripMenuItem_client_2)) {
            if(item.Equals(toolStripMenuItem_start_2)) { RunAccountAction(2, true); }
        } else if(menuItem.Equals(toolStripMenuItem_client_3)) {
            if(item.Equals(toolStripMenuItem_start_3)) { RunAccountAction(3, true); }
        }
    }

    private void materialButton_license_Click(object sender, EventArgs e) {
        using Form_License dialog_license = new();

        try {
            ModalOverlay.ShowDialog(this, dialog_license);
        } catch(Exception ex) {
            Trace.WriteLine(ex.StackTrace);
        }
    }

    private void materialButton_sponsor_Click(object sender, EventArgs e) {
        Process.Start(new ProcessStartInfo("https://github.com/byungmeo/GersangStation/discussions/26") { UseShellExecute = true });
    }

    private void materialButton_question_kakao_Click(object sender, EventArgs e) {
        Process.Start(new ProcessStartInfo("https://byungmeo.github.io/GersangStation/") { UseShellExecute = true });
    }

    private void materialCheckbox_mouseClip_CheckedChanged(object sender, EventArgs e) {
        ConfigManager.SetConfig("use_clip_mouse", materialCheckbox_mouseClip.Checked.ToString());

        if(materialCheckbox_mouseClip.Checked == true) {
            ClipMouse.Run();
            checkBox_clipToggleHotKey.Enabled = true;
            checkBox_clipDisableHotKey.Enabled = true;
            textBox_clipToggleHotKey.Enabled = true;
            checkBox_onlyFirstClip.Enabled = true;
        } else {
            ClipMouse.Stop(false);
            checkBox_clipToggleHotKey.Enabled = false;
            checkBox_clipDisableHotKey.Enabled = false;
            textBox_clipToggleHotKey.Enabled = false;
            checkBox_onlyFirstClip.Enabled = false;
        }
    }

    private void textBox_hotKey_KeyDown(object sender, KeyEventArgs e) {
        TextBox textBox = (TextBox)sender;
        string org = textBox.Text;

        // 조합 단축키 지원
        string comb = string.Empty;
        if(e.Control)
            comb = "Ctrl";
        else if(e.Alt)
            comb = "Alt";
        else if(e.Shift)
            comb = "Shift";

        if(e.KeyCode == Keys.ControlKey || e.KeyCode == Keys.Menu || e.KeyCode == Keys.ShiftKey) {
            textBox.Text = comb;
            ConfigManager.SetConfig("clip_toggle_hotkey", ((int)e.KeyCode).ToString());
        } else if(comb != string.Empty && e.KeyCode != Keys.ControlKey && e.KeyCode != Keys.Menu && e.KeyCode != Keys.ShiftKey) {
            textBox.Text = comb + " + " + e.KeyCode.ToString();
            ConfigManager.SetConfig("clip_toggle_hotkey", comb + "," + ((int)e.KeyCode).ToString());
        } else {
            textBox.Text = e.KeyCode.ToString();
            ConfigManager.SetConfig("clip_toggle_hotkey", ((int)e.KeyCode).ToString());
        }

        if(org != textBox.Text) {
            ClipMouse.UnregisterHotKey(this.Handle);
            ClipMouse.RegisterHotKey(this.Handle, ConfigManager.GetConfig("clip_toggle_hotkey"));
        }

        // Alt 키를 누르면 포커스 풀리는 현상 방지
        if(e.KeyCode == Keys.Menu)
            e.SuppressKeyPress = true;
    }

    private void checkBox_clipDisableHotKey_CheckedChanged(object sender, EventArgs e) {
        ConfigManager.SetConfig("use_clip_disable_hotkey", ((CheckBox)sender).Checked.ToString());
        ClipMouse.UpdateOptions();
    }

    private void checkBox_clipToggleHotKey_CheckedChanged(object sender, EventArgs e) {
        ConfigManager.SetConfig("use_clip_toggle_hotkey", ((CheckBox)sender).Checked.ToString());
    }

    private void checkBox_onlyFirstClip_CheckedChanged(object sender, EventArgs e) {
        ConfigManager.SetConfig("use_clip_only_first", ((CheckBox)sender).Checked.ToString());
        ClipMouse.ResetFirstWindow();
        ClipMouse.UpdateOptions();
    }

    private void linkLabel_clipInformation_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e) {
        Process.Start(new ProcessStartInfo("https://github.com/byungmeo/GersangStation/discussions/37") { UseShellExecute = true });
    }
    #endregion WinForm Component Event

    private string? ShowOtpDialog(bool retry, CancellationToken token) {
        using MaterialForm dialog_otp = new() {
            FormStyle = FormStyles.ActionBar_40,
            Sizable = false,
            StartPosition = FormStartPosition.CenterParent,
            Size = new Size(202, 136),
            Text = "OTP 입력",
            MaximizeBox = false,
            MinimizeBox = false,
            ShowInTaskbar = false,
        };

        MaterialTextBox2 textBox_otp = new MaterialTextBox2() {
            MaxLength = 8,
            Location = new Point(17, 82),
            Size = new Size(111, 36),
            UseTallSize = false,
            ImeMode = ImeMode.Disable // 전각으로 전환되지 않도록 비활성화
        };
        dialog_otp.Controls.Add(textBox_otp);

        MaterialButton button_confirm = new MaterialButton() {
            Text = "확인",
            Location = new Point(135, 82),
            AutoSize = false,
            Size = new Size(50, 36),
        };
        button_confirm.Click += (sender, e) => {
            if(!button_confirm.Enabled || textBox_otp.Text.Length != 8) {
                return;
            }

            if(!Regex.IsMatch(textBox_otp.Text, @"^[0-9]+$")) {
                return;
            }

            dialog_otp.DialogResult = DialogResult.OK;
        };

        using var timer = new System.Windows.Forms.Timer { Interval = 1000 };
        if (retry) {
            int seconds = 5;
            button_confirm.Enabled = false;
            button_confirm.Text = "5";
            timer.Tick += (_, _) => {
                button_confirm.Text = --seconds == 0 ? "확인" : seconds.ToString();
                if (seconds == 0) {
                    timer.Stop();
                    button_confirm.Enabled = true;
                }
            };
            timer.Start();
        }
        using var registration = token.Register(() => {
            if (dialog_otp.IsHandleCreated && !dialog_otp.IsDisposed)
                dialog_otp.BeginInvoke(() => { if (!dialog_otp.IsDisposed) dialog_otp.Close(); });
        });
        token.ThrowIfCancellationRequested();
        dialog_otp.Controls.Add(button_confirm);
        dialog_otp.AcceptButton = button_confirm;

        return ModalOverlay.ShowDialog(this, dialog_otp) == DialogResult.OK ? textBox_otp.Text : null;
    }

    private async Task GameStartAsync(int slot, Server server, string accountId, CancellationToken token) {
        string opt = (server == Server.Main) ? "" : (server == Server.Test) ? "test_" : "rnd_";
        string configKey = $"client_path_{opt}";
        string regKey;
        if(server == Server.Main) regKey = "InstallPath";
        else if(server == Server.Test) regKey = "TestPath";
        else regKey = "RNDPath";

        string client_path = ConfigManager.GetConfig(configKey + slot);
        if(client_path == "") {
            DialogResult dr = MessageBox.Show(this, "클라이언트 경로가 지정되어 있지 않습니다.\n설정 창으로 이동하시겠습니까?", "경로 미지정", MessageBoxButtons.OKCancel, MessageBoxIcon.Information);
            if(dr == DialogResult.OK) { OpenClientSettingDialog(); }
            return;
        }

        if(false == ClientCreator.IsValidPath(this, client_path, slot == 1, server)) return;

        string version_current = VersionChecker.GetCurrentVersion(this, ConfigManager.GetConfig(configKey + '1'));
        if (version_current.Length == 0) return;
        string folder = server == Server.Main ? "Gersang_Server" : server == Server.Test ? "Test_Server" : "RnD_Server";
        string version_latest = await VersionChecker.GetLatestVersionAsync(this, $"https://akgersang.xdn.kinxcdn.com/Gersang/Patch/{folder}/Client_Patch_File/Online/vsn.dat.gsz", token);
        token.ThrowIfCancellationRequested();
        if (version_latest.Length == 0) return;
        if(version_current != version_latest) {
            DialogResult dr = DialogResult.No;
            bool update = false;
            if(!bool.Parse(ConfigManager.GetConfig("is_auto_update"))) {
                dr = MessageBox.Show(this, "거상 업데이트가 가능합니다! (" + version_current + "->" + version_latest + ")\n프로그램 기능을 사용하여 업데이트 하시겠습니까?\n거상 스테이션은 공식 패치 프로그램보다\n더 빠르게 업데이트 가능합니다.",
                    "거상 패치", MessageBoxButtons.YesNo, MessageBoxIcon.Information);
            } else {
                update = true;
            }

            if(dr == DialogResult.Yes || update == true) {
                this.BeginInvoke(() => {
                    using Form_Patcher form_Patcher = new(server);

                    try {
                        ModalOverlay.ShowDialog(this, form_Patcher);
                    } catch(Exception ex) {
                        Trace.WriteLine(ex.StackTrace);
                    }
                });
                return;
            }
            Trace.WriteLine("일반 패치를 선택하였습니다.");
        }

        try {
            //해당 클라이언트의 경로를 레지스트리에 등록시킵니다.
            RegistryKey? registryKey = Registry.CurrentUser.OpenSubKey(@"SOFTWARE\JOYON\Gersang\Korean", RegistryKeyPermissionCheck.ReadWriteSubTree);
            if(registryKey != null) {
                registryKey.SetValue(regKey, client_path);
                registryKey.Close();
            }
        } catch(Exception ex) {
            Trace.WriteLine(ex.Message);
            Trace.WriteLine(ex.StackTrace);
        }

        string? value = null;
        try {
            //Gersang Game Starter 경로가 저장되어있는 레지스트리 경로에 접근하여 경로를 얻습니다.
            value = Registry.ClassesRoot.OpenSubKey("Gersang").OpenSubKey("shell").OpenSubKey("open").OpenSubKey("command").GetValue("").ToString();
        } catch(Exception ex) {
            Trace.WriteLine(ex.Message);
            Trace.WriteLine(ex.StackTrace);
            value = null;
        }

        string starterPath; //거상 스타터의 경로를 저장
        //GameStarter 경로를 찾을 수 없는 경우, Starter 다운로드 안내창을 띄웁니다.
        if(value == null) {
            OpenGersangStarterInstallDialog();
            return;
        } else {
            starterPath = value.Replace(@"""", String.Empty);
        }

        //레지스트리에 저장된 GameStarter의 경로에 실제로 Starter가 설치되어 있지 않은 경우, 다운로드 안내창을 띄웁니다.
        if(!File.Exists(starterPath)) {
            OpenGersangStarterInstallDialog();
            return;
        }

        if(!CanUseGameLaunchSocket()) return;

        string param = (server == Server.Main) ? "main" : (server == Server.Test) ? "test" : "inak";
        await VerifyLaunchAccountAsync(accountId, token);
        var core = webView_main!.CoreWebView2;
        ulong document = accountBrowser!.DocumentId;
        using var starter = Process.Start(new ProcessStartInfo(starterPath))
            ?? throw new InvalidOperationException("게임 스타터를 시작하지 못했습니다.");
        // Preserve the original socket startup delay without waiting for the external process to exit.
        await Task.Delay(TimeSpan.FromSeconds(2), token);
        accountBrowser.EnsureDocument(document, token);
        await VerifyLaunchAccountAsync(accountId, token);
        accountBrowser.EnsureDocument(document, token);
        await core.ExecuteScriptAsync($"socketStart('{param}')");
    }

    private bool CanUseGameLaunchSocket() {
        try {
            // 외부 스타터의 예외는 직접 받을 수 없으므로 같은 주소를 미리 확인합니다.
            // 스타터가 주소를 사용할 수 있도록 검사 직후 반드시 해제합니다.
            using Socket socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp) {
                ExclusiveAddressUse = true
            };
            socket.Bind(new IPEndPoint(IPAddress.Loopback, 1818));
            socket.Listen(1);
            return true;
        } catch(SocketException ex) when(ex.SocketErrorCode is SocketError.AddressAlreadyInUse or SocketError.AccessDenied) {
            Logger.Log("GameStart localhost:1818 주소 충돌", ex);
            const string helpUrl = "https://github.com/byungmeo/GersangStation/discussions/198";
            MessageBox.Show(this,
                "게임 실행에 필요한 localhost:1818 주소를 사용할 수 없습니다.\n" +
                "이 안내창을 닫으면 해결방법 안내 웹사이트가 열립니다.\n해결방법을 확인한 후 다시 시도해 주세요.",
                "게임 실행 통신 오류", MessageBoxButtons.OK, MessageBoxIcon.Error);
            try {
                OpenUrl(helpUrl);
            } catch(Exception browserException) {
                Logger.Log("게임 실행 통신 오류 도움말 열기 실패", browserException);
                MessageBox.Show(this,
                    "해결방법 안내 웹사이트를 열지 못했습니다.\n아래 주소를 브라우저에서 직접 열어주세요.\n\n" + helpUrl,
                    "도움말 열기 실패", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            return false;
        } catch(SocketException ex) {
            // 주소 충돌로 확인되지 않은 검사 오류는 기록하고 기존 스타터 실행을 유지합니다.
            Logger.Log("GameStart localhost:1818 주소 확인 실패", ex);
            return true;
        }
    }

    private void OpenGersangStarterInstallDialog() {
        if(MessageBox.Show("GersangGameStarter가 설치되어 있지 않습니다.\n다운로드 받으시겠습니까? (거상 공식 다운로드 링크입니다)", "게임 실행 실패", MessageBoxButtons.YesNo, MessageBoxIcon.Error) == DialogResult.Yes) {
            try {
                Process.Start(new ProcessStartInfo(url_installStarter) { UseShellExecute = true });
            } catch(Exception ex2) {
                Trace.WriteLine(ex2.Message);
                Trace.WriteLine(ex2.StackTrace);
            }
        } else {
            MessageBox.Show("거상 홈페이지 -> 자료실 -> 클라이언트 -> GersangGameStarter 수동 설치\n위 경로에서 거상 실행기를 다운로드 받으셔야 게임 실행이 가능합니다.", "게임 실행 실패", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }

    private void OpenShortcuttSettingDialog() {
        using Form_ShortcutSetting dialog_shortcutSetting = new();

        try {
            ModalOverlay.ShowDialog(this, dialog_shortcutSetting);
            LoadShortcut();
        } catch(Exception ex) {
            Trace.WriteLine(ex.StackTrace);
        }
    }

    private void OpenClientSettingDialog() {
        using Form_ClientSetting dialog_clientSetting = new(currentServer);

        try {
            ModalOverlay.ShowDialog(this, dialog_clientSetting);
        } catch(Exception ex) {
            Trace.WriteLine(ex.StackTrace);
        }
    }

    private void OpenAccountSettingDialog() {
        if (accountBusy) return;
        using Form_AccountSetting dialog_accountSetting = new();

        try {
            ModalOverlay.ShowDialog(this, dialog_accountSetting);
            LoadAccountComboBox();
        } catch(Exception ex) {
            Trace.WriteLine(ex.StackTrace);
        }
    }

    private void comboBox_selectServer_SelectedIndexChanged(object sender, EventArgs e) {
        ComboBox comboBox = (ComboBox)sender;
        currentServer = (Server)comboBox.SelectedIndex;
        ConfigManager.SetConfig("current_server", comboBox.SelectedIndex.ToString());
    }
} //Form1
//namespace
