using GersangStation.Shared.GameWindows.Placement;
using GersangStation.Shared.MouseConfinement;
using IWshRuntimeLibrary;
using System.Configuration;

namespace GersangStation.Modules;
internal static partial class ConfigManager {
    private static readonly Lock WriteLock = new();

    // config_version과 accounts는 신규 생성 및 마이그레이션 단계에서만 초기화합니다.
    private static readonly Dictionary<string, string> GeneralDefaults = new(StringComparer.OrdinalIgnoreCase) {
            { "current_preset", "1" },
            { "current_server", "0" },
            { "client_path_1", "" },
            { "client_path_2", "" },
            { "client_path_3", "" },
            { "client_path_test_1", "" },
            { "client_path_test_2", "" },
            { "client_path_test_3", "" },
            { "client_path_rnd_1", "" },
            { "client_path_rnd_2", "" },
            { "client_path_rnd_3", "" },
            { "shortcut_name", "거상공홈;미설정;미설정;미설정;" },
            { "shortcut_1", "https://www.gersang.co.kr/main/index.gs" },
            { "shortcut_2", "" },
            { "shortcut_3", "" },
            { "shortcut_4", "" },
            { "directory_name_client_2", "Gersang2" },
            { "directory_name_client_3", "Gersang3" },
            { "directory_name_client_test_2", "GerTest2" },
            { "directory_name_client_test_3", "GerTest3" },
            { "directory_name_client_rnd_2", "CheonRa2" },
            { "directory_name_client_rnd_3", "CheonRa3" },
            { "is_auto_update", "True" },
            { "winforms_manifest_url", "https://raw.githubusercontent.com/byungmeo/GersangStation/master/metadata/winforms-release-manifest.json" },
            { "winforms_release_manifest_url", "https://raw.githubusercontent.com/byungmeo/GersangStation/master/metadata/winforms-release-manifest.json" },
            { "winforms_announcement_manifest_url", "https://raw.githubusercontent.com/byungmeo/GersangStation/master/metadata/winforms-announcements-manifest.json" },
            { "winforms_sponsors_manifest_url", "https://raw.githubusercontent.com/byungmeo/GersangStation/master/metadata/winforms-sponsors-manifest.json" },
            { "prev_announcement", "" },
            { "last_seen_announcement_id", "" },
            { MouseConfinementKey, FormatMouseConfinement(MouseConfinementSettings.Default) },
            { WindowSwitchKey, FormatWindowSwitch(WindowSwitchOptions.Default) },
            { GameWindowPlacementKey, FormatGameWindowPlacement(GameWindowPlacementSettings.Default) },
            { "use_symbolic", "True" }
        };

    public static void Validation() {
        if(false == ExistsConfigFile()) {
            string msg = "바탕화면에 바로가기를 생성하시겠습니까?";
            DialogResult dr = CenteredMessageBox.Show(Form.ActiveForm, msg, "바로가기 생성", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if(dr == DialogResult.Yes) {
                try {
                    string path = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                    string shortcutFileName = path + "\\GersangStation.exe - 바로 가기.lnk";
                    FileInfo shortcutFile = new FileInfo(shortcutFileName);
                    // 이미 바탕화면에 바로가기가 있다면 삭제
                    if(shortcutFile.Exists) System.IO.File.Delete(shortcutFile.FullName);
                    // 바로가기 생성
                    WshShell wsh = new WshShell();
                    IWshShortcut Link = wsh.CreateShortcut(shortcutFile.FullName);
                    // 원본 파일의 경로 설정
                    Link.TargetPath = Application.ExecutablePath;
                    Link.Save();
                } catch(Exception ex) {
                    CenteredMessageBox.Show(Form.ActiveForm, "바로가기 생성 도중 오류가 발생하였습니다.\n" + ex.Message, "오류 발생", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    InitializeSettings();
                    return;
                }
            }

            msg = "이전 버전에서 입력한 계정정보를 불러오시겠습니까?\n자세한 방법은 설치 웹사이트를 참고 바랍니다.";
            dr = CenteredMessageBox.Show(Form.ActiveForm, msg, "이전 설정 불러오기", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if(dr == DialogResult.Yes) {
                OpenFileDialog openFileDialog = new OpenFileDialog() { Filter = "설정파일|*.config" };
                dr = openFileDialog.ShowDialog();
                if(dr == DialogResult.OK) {
                    //File경로와 File명을 모두 가지고 온다.
                    string fileFullPath = openFileDialog.FileName;
                    string destPath = Application.StartupPath + "\\GersangStation.dll.config";
                    System.IO.File.Copy(fileFullPath, destPath, true);
                    ConfigurationManager.RefreshSection("appSettings");
                    InitializeSettings();
                    return;
                }
            }
            InitializeSettings();
        }
        else InitializeSettings();
    }

    private static bool ExistsConfigFile() {
        return System.IO.File.Exists(Application.StartupPath + @"\GersangStation.dll.config");
    }

    public static string GetConfig(string key) {
        string? value = ConfigurationManager.AppSettings[key];
        if(value == null) { return ""; }
        return value;
    }

    public static void SetConfig(string key, string value) {
        UpdateSettings(settings => settings[key].Value = value);
    }

    // 변경 도중 예외가 발생해도 다음 저장에 미완료 변경 사항이 섞이지 않도록 분리합니다.
    private static void UpdateSettings(Action<KeyValueConfigurationCollection> update) {
        lock (WriteLock) {
            var config = ConfigurationManager.OpenExeConfiguration(ConfigurationUserLevel.None);
            update(config.AppSettings.Settings);
            config.Save(ConfigurationSaveMode.Modified);
            ConfigurationManager.RefreshSection("appSettings");
        }
    }
}
