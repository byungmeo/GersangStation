using System.Configuration;

namespace GersangStation.Modules;

internal sealed record SavedAccount(string Id, string Nickname) {
    public string DisplayName => string.IsNullOrEmpty(Nickname) ? Id : Nickname;
    public override string ToString() => DisplayName == Id ? Id : $"{Id} ({Nickname})";
}

internal static partial class ConfigManager {
    private const string ListKey = "account_list";
    private const string Suffix = "_nickname";
    private static readonly StringComparer KeyComparer = StringComparer.OrdinalIgnoreCase;

    private static string[] ParseIds(string list) => list.Split(';', StringSplitOptions.RemoveEmptyEntries);

    public static SavedAccount[] GetAccounts() =>
        ParseIds(GetConfig(ListKey))
            .Select(id => new SavedAccount(id, GetConfig(id + Suffix))).ToArray();

    public static void AddAccount(string id, string password, string nickname) =>
        SaveAccount(null, id, password, nickname);

    // 비밀번호를 수정하지 않은 경우 기존 DPAPI 값을 그대로 유지합니다.
    public static void UpdateAccount(SavedAccount original, string id, string? password, string nickname) =>
        SaveAccount(original, id, password, nickname);

    private static void SaveAccount(SavedAccount? original, string id, string? password, string nickname) {
        if (string.IsNullOrWhiteSpace(id) || id.Contains(' ') || id.Contains(';'))
            throw new InvalidDataException("아이디에 공백이나 세미콜론(;)을 사용할 수 없습니다.");
        if (password == "" || (original == null && password == null))
            throw new InvalidDataException("비밀번호를 입력해주세요.");

        UpdateSettings(settings => {
            var ids = ReadIds(settings);
            if (original != null) ValidateExistingAccounts(settings, ids);
            int index = original == null ? -1 : FindOriginal(settings, ids, original);
            bool changeKey = original?.Id != id;
            if (changeKey) CheckNewAccountKeys(settings, ids, id);

            string displayName = nickname == "" ? id : nickname;
            if (ids.Where((_, i) => i != index).Any(other =>
                (settings[other + Suffix]?.Value is { Length: > 0 } alias ? alias : other) == displayName))
                throw new InvalidDataException("이미 동일한 별명이 존재합니다.");

            string encrypted = password == null ? settings[original!.Id].Value : EncryptionSupporter.Protect(password);
            if (original == null) {
                AdjustPresets(settings, ids.Count, null);
                // 기존 목록의 빈 항목이나 구분자까지 그대로 두고 새 ID만 추가합니다.
                var list = settings[ListKey];
                string separator = list.Value.Length == 0 || list.Value.EndsWith(';') ? "" : ";";
                list.Value += separator + id + ";";
            } else if (changeKey) {
                settings.Remove(original.Id);
                settings.Remove(original.Id + Suffix);
                ids[index] = id;
                WriteIds(settings, ids);
            }

            if (changeKey) {
                settings.Add(id, encrypted);
            } else if (password != null) {
                settings[id].Value = encrypted;
            }
            if (settings[id + Suffix] == null) settings.Add(id + Suffix, nickname);
            else settings[id + Suffix].Value = nickname;
        });
    }

    public static void RemoveAccount(SavedAccount original) {
        UpdateSettings(settings => {
            var ids = ReadIds(settings);
            ValidateExistingAccounts(settings, ids);
            int index = FindOriginal(settings, ids, original);
            AdjustPresets(settings, ids.Count, index + 1);
            ids.RemoveAt(index);
            settings.Remove(original.Id);
            settings.Remove(original.Id + Suffix);
            WriteIds(settings, ids);
        });
    }

    private static List<string> ReadIds(KeyValueConfigurationCollection settings) {
        string list = settings[ListKey]?.Value ?? throw new InvalidDataException("계정 목록 설정이 없습니다.");
        return ParseIds(list).ToList();
    }

    private static void CheckNewAccountKeys(KeyValueConfigurationCollection settings, List<string> ids, string id) {
        if (ids.Contains(id))
            throw new InvalidDataException("이미 동일한 계정이 존재합니다.");

        // appSettings 키는 대소문자를 구분하지 않습니다. 값이 누락된 계정의 키도 보호합니다.
        string nicknameKey = id + Suffix;
        if (settings[id] != null || settings[nicknameKey] != null ||
            IsReservedKey(id) || IsReservedKey(nicknameKey) ||
            ids.Any(existing => KeyComparer.Equals(existing, id) ||
                KeyComparer.Equals(existing, nicknameKey) || KeyComparer.Equals(existing + Suffix, id)))
            throw new InvalidDataException("아이디 또는 별명 저장 키가 기존 설정과 충돌합니다.");
    }

    private static void ValidateExistingAccounts(KeyValueConfigurationCollection settings, List<string> ids) {
        var keys = new HashSet<string>(KeyComparer);
        foreach (string id in ids) {
            if (string.IsNullOrWhiteSpace(id) || !keys.Add(id) || !keys.Add(id + Suffix) ||
                IsReservedKey(id) || IsReservedKey(id + Suffix) ||
                string.IsNullOrEmpty(settings[id]?.Value))
                throw new InvalidDataException("저장된 계정 정보가 누락되었거나 설정 키가 중복되어 변경할 수 없습니다.");
        }
    }

    private static int FindOriginal(KeyValueConfigurationCollection settings, List<string> ids, SavedAccount original) {
        int index = ids.IndexOf(original.Id);
        if (index < 0 || (settings[original.Id + Suffix]?.Value ?? "") != original.Nickname)
            throw new InvalidDataException("계정 정보가 변경되었습니다. 계정 설정을 다시 열어주세요.");
        return index;
    }

    private static void WriteIds(KeyValueConfigurationCollection settings, List<string> ids) =>
        settings[ListKey].Value = ids.Count == 0 ? "" : string.Join(';', ids) + ";";

    private static string PresetKey(int preset) => $"current_comboBox_index_preset_{preset}";

    public static int[]? GetPreset(int preset, int count) =>
        ParsePreset(GetConfig(PresetKey(preset)), count);

    // 0은 미선택, 1~count는 저장 계정, 이후 3개는 SNS입니다.
    private static int[]? ParsePreset(string? value, int count) {
        var slots = value?.Split(';');
        if (slots?.Length != 3) return null;
        int[] indices = new int[3];
        for (int i = 0; i < indices.Length; i++) {
            if (!int.TryParse(slots[i], out int index) || index < 0 || index > count + 3) return null;
            indices[i] = index;
        }
        return indices;
    }

    private static void AdjustPresets(KeyValueConfigurationCollection settings, int count, int? removed) {
        for (int preset = 1; preset <= 4; preset++) {
            var entry = settings[PresetKey(preset)];
            var slots = ParsePreset(entry?.Value, count) ??
                throw new InvalidDataException($"프리셋 {preset}의 계정 선택 정보가 올바르지 않아 변경할 수 없습니다.");
            for (int i = 0; i < slots.Length; i++) {
                if (removed is int index) {
                    if (slots[i] == index) slots[i] = 0;
                    else if (slots[i] > index) slots[i]--;
                } else if (slots[i] > count) {
                    slots[i]++;
                }
            }
            entry!.Value = string.Join(';', slots);
        }
    }
}
