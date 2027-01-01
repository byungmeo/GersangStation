using System.Configuration;
using System.Security.Cryptography;
using System.Text;
using System.Xml.Linq;

namespace GersangStation.Modules;

internal static partial class ConfigManager {
    private const string VersionKey = "config_version";
    private const int CurrentVersion = 1;
    private const string LegacyList = "account_list";
    private const string LegacySuffix = "_nickname";
    private const string LegacyPreset = "current_comboBox_index_preset_";

    private static void InitializeSettings() {
        lock (WriteLock) {
            var config = ConfigurationManager.OpenExeConfiguration(ConfigurationUserLevel.None);
            var settings = config.AppSettings.Settings;
            string? marker = settings[VersionKey]?.Value;
            int version = 0;
            // 구버전에는 config_version 자체가 계정의 비밀번호 키일 수 있습니다.
            if (!string.IsNullOrWhiteSpace(marker) && !IsProtectedValue(marker) &&
                (!int.TryParse(marker, out version) || version < 0 || version > CurrentVersion))
                throw new InvalidDataException("지원하지 않는 설정 버전입니다. 최신 버전을 확인해주세요.");

            bool migrate = version < CurrentVersion;
            if (version < 1) MigrateToVersion1(config.AppSettings);
            ReadAccounts(settings[AccountsKey]?.Value ?? throw new InvalidDataException("계정 데이터가 없습니다."));

            bool changed = migrate;
            if (settings["current_preset"] is { } active &&
                (!int.TryParse(active.Value, out int preset) || preset is < 1 or > 4)) {
                active.Value = "1";
                changed = true;
            }
            foreach (var (key, value) in GeneralDefaults) {
                if (settings[key] == null) settings.Add(key, value);
                else if (value != "" && settings[key].Value == "") settings[key].Value = value;
                else continue;
                changed = true;
            }
            if (!changed) return;
            if (migrate) SaveVerifiedMigration(config);
            else config.Save(ConfigurationSaveMode.Modified);
            ConfigurationManager.RefreshSection("appSettings");
        }
    }

    private static void MigrateToVersion1(AppSettingsSection section) {
        var settings = section.Settings;
        string? previous = settings[AccountsKey]?.Value;
        if (previous?.TrimStart().StartsWith('{') == true) {
            // 버전 키만 유실된 파일을 빈 계정으로 덮어쓰지 않습니다.
            if (!string.IsNullOrEmpty(settings[LegacyList]?.Value))
                throw new InvalidDataException("이전 계정 목록과 새 계정 데이터가 함께 있습니다. 설정 파일을 확인해주세요.");
            ReadAccounts(previous);
            settings.Remove(VersionKey);
            settings.Add(VersionKey, "1");
            return;
        }

        var ids = (settings[LegacyList]?.Value ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries);
        var store = AccountStore.Empty();
        var byId = new Dictionary<string, SavedAccount>(StringComparer.OrdinalIgnoreCase);
        var remove = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { LegacyList, AccountsKey, VersionKey };
        var exact = ReadLegacyKeys(section);
        foreach (string id in ids) {
            if (string.IsNullOrWhiteSpace(id)) {
                remove.Add(id);
                remove.Add(id + LegacySuffix);
                continue;
            }
            if (byId.ContainsKey(id) || id.Equals(LegacyList, StringComparison.OrdinalIgnoreCase)) continue;

            string? password = exact.GetValueOrDefault(id) ?? settings[id]?.Value;
            // 기존 일반 설정값을 비밀번호로 오인하지 않습니다.
            if (GeneralDefaults.ContainsKey(id) && !IsProtectedValue(password)) continue;
            remove.Add(id);
            remove.Add(id + LegacySuffix);
            if (string.IsNullOrWhiteSpace(password) || HasBlankPassword(password)) continue;

            string nickname = exact.GetValueOrDefault(id + LegacySuffix) ?? settings[id + LegacySuffix]?.Value ?? "";
            if (IsProtectedValue(nickname)) nickname = "";
            var account = new SavedAccount(Guid.NewGuid(), id, nickname, password);
            byId.Add(id, account);
            store.Items.Add(account);
        }

        var oldSlots = ids.Select(id => byId.GetValueOrDefault(id)?.Key.ToString()).ToArray();
        // 정리하기 전의 인덱스를 기준으로 중복 계정과 SNS 위치를 복원합니다.
        for (int p = 0; p < store.Presets.Length; p++) {
            string key = LegacyPreset + (p + 1);
            var slots = settings[key]?.Value.Split(';') ?? [];
            for (int i = 0; i < Math.Min(3, slots.Length); i++) {
                if (!int.TryParse(slots[i], out int index) || index <= 0) continue;
                if (index <= ids.Length) store.Presets[p][i] = oldSlots[index - 1];
                else if (index <= ids.Length + AccountStore.Providers.Length)
                    store.Presets[p][i] = AccountStore.Providers[index - ids.Length - 1];
            }
            remove.Add(key);
        }

        // 알 수 없는 일반 설정은 유지하고, 목록에서 분리된 DPAPI 값과 별명만 정리합니다.
        foreach (string key in settings.AllKeys) {
            if (GeneralDefaults.ContainsKey(key)) continue;
            if (string.IsNullOrWhiteSpace(key) || key.EndsWith(LegacySuffix, StringComparison.OrdinalIgnoreCase) ||
                IsProtectedValue(settings[key].Value)) remove.Add(key);
        }
        foreach (string key in remove) settings.Remove(key);
        settings.Add(AccountsKey, SerializeAccounts(store));
        settings.Add(VersionKey, "1");
    }

    // appSettings는 대소문자만 다른 키의 마지막 값만 반환하므로 원본 XML에서 먼저 찾습니다.
    private static Dictionary<string, string> ReadLegacyKeys(AppSettingsSection section) {
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        string? xml = section.SectionInformation.GetRawXml();
        if (string.IsNullOrEmpty(xml)) return values;
        foreach (var element in XElement.Parse(xml).Elements()) {
            if (element.Name == "clear") values.Clear();
            if (element.Attribute("key")?.Value is not string key) continue;
            if (element.Name == "remove") values.Remove(key);
            if (element.Name == "add") values[key] = element.Attribute("value")?.Value ?? "";
        }
        return values;
    }

    // Windows DPAPI 헤더의 Base64 접두부입니다. 다른 사용자로 실행해도 식별할 수 있습니다.
    private static bool IsProtectedValue(string? value) =>
        value?.StartsWith("AQAAANCMnd8BFdERjHoAwE/Cl+", StringComparison.Ordinal) == true;

    private static bool HasBlankPassword(string encrypted) {
        try {
            byte[] bytes = ProtectedData.Unprotect(Convert.FromBase64String(encrypted), null, DataProtectionScope.CurrentUser);
            try {
                return string.IsNullOrWhiteSpace(Encoding.UTF8.GetString(bytes));
            } finally {
                CryptographicOperations.ZeroMemory(bytes);
            }
        } catch (Exception ex) when (ex is FormatException or CryptographicException) {
            // 다른 Windows 사용자로 가져온 암호문을 공백으로 간주해 삭제하지 않습니다.
            return false;
        }
    }

    private static void SaveVerifiedMigration(Configuration config) {
        string path = config.FilePath;
        string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try {
            var expected = config.AppSettings.Settings;
            config.SaveAs(temp, ConfigurationSaveMode.Modified);
            var mapped = new ExeConfigurationFileMap { ExeConfigFilename = temp };
            var saved = ConfigurationManager.OpenMappedExeConfiguration(mapped, ConfigurationUserLevel.None).AppSettings.Settings;
            if (saved.Count != expected.Count || expected.AllKeys.Any(k => saved[k]?.Value != expected[k].Value))
                throw new InvalidDataException("이전 설정을 변환한 결과가 일치하지 않습니다.");
            ReadAccounts(saved[AccountsKey].Value);
            if (System.IO.File.Exists(path)) System.IO.File.Replace(temp, path, null);
            else System.IO.File.Move(temp, path);
        } finally {
            System.IO.File.Delete(temp);
        }
    }
}
