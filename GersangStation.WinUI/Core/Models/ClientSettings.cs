using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Text.Json.Serialization;

namespace Core.Models;

public sealed class AllServerClientSettings
{
    [JsonPropertyName("Servers")]
    public Dictionary<GameServer, ClientSettings> Servers { get; set; } = [];
}

public enum MultiClientMode
{
    Link,
    CopyPaste
}

public sealed class ClientSettings : INotifyPropertyChanged
{
    public const string StationManagedMultiClientSuffix = "_CreatedByStation";

    [JsonIgnore] private string _installPath = string.Empty;
    private MultiClientMode _multiClientMode;
    private string _manualClient2Path = string.Empty;
    private string _manualClient3Path = string.Empty;

    [JsonPropertyName("InstallPath")]
    public string InstallPath
    {
        get => _installPath;
        set => SetProperty(ref _installPath, value);
    }

    public MultiClientMode MultiClientMode
    {
        get => _multiClientMode;
        set => SetProperty(ref _multiClientMode, value);
    }

    public string ManualClient2Path
    {
        get => _manualClient2Path;
        set => SetProperty(ref _manualClient2Path, value ?? string.Empty);
    }

    public string ManualClient3Path
    {
        get => _manualClient3Path;
        set => SetProperty(ref _manualClient3Path, value ?? string.Empty);
    }

    [JsonIgnore] public string TempPathRoot => $"{InstallPath}\\PatchTemp";
    [JsonIgnore] public string Client2Path => BuildStationManagedMultiClientPath(2);
    [JsonIgnore] public string Client3Path => BuildStationManagedMultiClientPath(3);

    public string GetLaunchInstallPath(int clientIndex)
    {
        string path = (clientIndex, MultiClientMode) switch
        {
            (0, _) => InstallPath,
            (1, MultiClientMode.CopyPaste) => ManualClient2Path,
            (2, MultiClientMode.CopyPaste) => ManualClient3Path,
            (1, _) => Client2Path,
            (2, _) => Client3Path,
            _ => throw new ArgumentOutOfRangeException(nameof(clientIndex))
        };
        return MultiClientMode == MultiClientMode.CopyPaste ? path?.Trim() ?? string.Empty : path;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>
    /// 메인 클라이언트의 형제 폴더로 거상스테이션 관리 다클라 경로를 만듭니다.
    /// </summary>
    private string BuildStationManagedMultiClientPath(int clientNumber)
    {
        if (string.IsNullOrWhiteSpace(InstallPath))
            return string.Empty;

        string installPath = Path.TrimEndingDirectorySeparator(InstallPath.Trim());
        return $"{installPath}{clientNumber}{StationManagedMultiClientSuffix}";
    }

    private bool SetProperty<T>(ref T storage, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(storage, value))
            return false;

        storage = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        return true;
    }
}
