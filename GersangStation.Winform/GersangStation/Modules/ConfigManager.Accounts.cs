using System.Text.Json;
using System.Text.Json.Serialization;

namespace GersangStation.Modules;

internal sealed record SavedAccount(Guid Key, string Id, string Nickname, string Password) {
    [JsonIgnore]
    public string DisplayName => string.IsNullOrEmpty(Nickname) ? Id : Nickname;
    public override string ToString() => DisplayName == Id ? Id : $"{Id} ({Nickname})";
}

// 프리셋은 화면 인덱스 대신 계정 GUID, SNS 코드, 미선택(null)을 저장합니다.
internal sealed record AccountStore(List<SavedAccount> Items, string?[][] Presets) {
    internal static readonly string[] Providers = ["SNS_NAVER", "SNS_KAKAO", "SNS_GOOGLE"];
    public static AccountStore Empty() => new([], [new string?[3], new string?[3], new string?[3], new string?[3]]);

    public string? SelectionAt(int index) {
        if (index == 0) return null;
        if (index <= Items.Count) return Items[index - 1].Key.ToString();
        return Providers[index - Items.Count - 1];
    }

    public int IndexOf(string? selection) {
        if (selection == null) return 0;
        int provider = Array.IndexOf(Providers, selection);
        if (provider >= 0) return Items.Count + 1 + provider;
        return Items.FindIndex(account => account.Key.ToString() == selection) + 1;
    }

    public void Validate() {
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var keys = new HashSet<Guid>();
        if (Items == null || Items.Any(a => a == null || a.Key == Guid.Empty || !keys.Add(a.Key) ||
            string.IsNullOrWhiteSpace(a.Id) || !ids.Add(a.Id) || a.Nickname == null ||
            string.IsNullOrWhiteSpace(a.Password)))
            throw new InvalidDataException("저장된 계정 정보를 확인할 수 없습니다.");
        if (Presets is not { Length: 4 } || Presets.Any(p => p is not { Length: 3 } ||
            p.Any(value => value != null && IndexOf(value) == 0)))
            throw new InvalidDataException("저장된 프리셋을 확인할 수 없습니다.");
    }
}

internal static partial class ConfigManager {
    private const string AccountsKey = "accounts";
    private static JsonSerializerOptions AccountJson => JsonSerializerOptions.Web;

    private static string SerializeAccounts(AccountStore store) {
        store.Validate();
        return JsonSerializer.Serialize(store, AccountJson);
    }

    private static AccountStore ReadAccounts(string json) {
        try {
            var store = JsonSerializer.Deserialize<AccountStore>(json, AccountJson)
                ?? throw new InvalidDataException("계정 데이터가 없습니다.");
            store.Validate();
            return store;
        } catch (JsonException ex) {
            throw new InvalidDataException("계정 데이터 형식을 읽을 수 없습니다.", ex);
        }
    }

    public static AccountStore GetAccounts() => ReadAccounts(GetConfig(AccountsKey));

    public static string GetPassword(string id) {
        var account = GetAccounts().Items.Find(a => a.Id == id);
        return account == null ? "" : EncryptionSupporter.Unprotect(account.Password);
    }

    private static void UpdateAccounts(Action<AccountStore> update) {
        UpdateSettings(settings => {
            var entry = settings[AccountsKey];
            var store = ReadAccounts(entry.Value);
            update(store);
            entry.Value = SerializeAccounts(store);
        });
    }

    public static void SetPresetSlot(int preset, int slot, string? selection) =>
        UpdateAccounts(store => store.Presets[preset - 1][slot] = selection);

    public static void AddAccount(string id, string password, string nickname) =>
        SaveAccount(null, id, password, nickname);

    public static void UpdateAccount(SavedAccount original, string id, string? password, string nickname) =>
        SaveAccount(original, id, password, nickname);

    private static void SaveAccount(SavedAccount? original, string id, string? password, string nickname) {
        if (string.IsNullOrWhiteSpace(id) || id.Contains(' ') || id.Contains(';'))
            throw new InvalidDataException("아이디에 공백이나 세미콜론(;)을 사용할 수 없습니다.");
        if ((original == null || password != null) && string.IsNullOrWhiteSpace(password))
            throw new InvalidDataException("비밀번호를 입력해주세요.");

        UpdateAccounts(store => {
            int index = original == null ? -1 : FindOriginal(store, original);
            if (store.Items.Any(a => a.Key != original?.Key && a.Id.Equals(id, StringComparison.OrdinalIgnoreCase)))
                throw new InvalidDataException("이미 동일한 계정이 존재합니다.");

            var account = new SavedAccount(original?.Key ?? Guid.NewGuid(), id, nickname,
                password == null ? original!.Password : EncryptionSupporter.Protect(password));
            if (store.Items.Any(a => a.Key != account.Key && a.DisplayName == account.DisplayName))
                throw new InvalidDataException("이미 동일한 별명이 존재합니다.");

            if (index < 0) store.Items.Add(account);
            else store.Items[index] = account;
        });
    }

    private static int FindOriginal(AccountStore store, SavedAccount original) {
        int index = store.Items.IndexOf(original);
        if (index < 0) throw new InvalidDataException("계정 정보가 변경되었습니다. 계정 설정을 다시 열어주세요.");
        return index;
    }

    public static void RemoveAccount(SavedAccount original) {
        UpdateAccounts(store => {
            store.Items.RemoveAt(FindOriginal(store, original));
            string key = original.Key.ToString();
            foreach (var preset in store.Presets)
                for (int i = 0; i < preset.Length; i++)
                    if (preset[i] == key) preset[i] = null;
        });
    }

    public static void MoveAccount(SavedAccount original, int offset) {
        UpdateAccounts(store => {
            int from = FindOriginal(store, original);
            int to = from + offset;
            if (to < 0 || to >= store.Items.Count) throw new InvalidDataException("계정 순서를 변경할 수 없습니다.");
            store.Items.RemoveAt(from);
            store.Items.Insert(to, original);
        });
    }
}
