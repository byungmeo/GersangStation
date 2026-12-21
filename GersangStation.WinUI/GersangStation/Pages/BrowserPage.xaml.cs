using Core;
using GersangStation.Shared.GersangWebsite.Authentication;
using Core.Models;
using GersangStation.Controls;
using GersangStation.Diagnostics;
using GersangStation.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using Microsoft.Web.WebView2.Core;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Threading.Tasks;
using Windows.Storage;
using Windows.Storage.Streams;
using Windows.System;

namespace GersangStation.Main;

/// <summary>
/// 브라우저 페이지 진입 시 함께 전달할 초기 URL 정보를 나타냅니다.
/// </summary>
public sealed record WebViewPageNavigationParameter(string Url);

/// <summary>
/// An empty page that can be used on its own or navigated to within a Frame.
/// </summary>
public sealed partial class WebViewPage : Page, INotifyPropertyChanged, IDisposable
{
    private const string FavoriteFaviconFolderName = "browser-favicons";
    private bool _initialized;
    private MainWindow? _shellWindow;
    private WebView2 WebView => _shellWindow!.BrowserSession.View;
    private bool _isCurrentPageFavorited;
    private bool _suppressUserSelectionChanged;
    private WebViewManager? _webviewManager;

    public ObservableCollection<Account> Accounts { get; } = [];
    public bool CanSelectAccount => _shellWindow?.GameLaunchCoordinator.CanLogin != false;
    public bool CanUseBrowser => _webviewManager?.IsMaintenanceInProgress != true;
    public ObservableCollection<BrowserFavorite> Favorites { get; } = [];

    private readonly BrowserNoticeView _noticeView;
    /// <summary>셸이 WebView 위에 표시합니다. 도구 모음과 WebView의 배치는 바꾸지 않습니다.</summary>
    internal FrameworkElement NoticeContent => _noticeView;
    private InfoBar BrowserAccountsInfoBar => _noticeView.AccountsNotice;
    private InfoBar FavoriteRecoveryInfoBar => _noticeView.FavoriteRecoveryNotice;
    private InfoBar FavoriteOperationInfoBar => _noticeView.FavoriteOperationNotice;

    public Visibility FavoritesVisibility => Favorites.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
    public string FavoriteButtonGlyph => _isCurrentPageFavorited ? "\uE735" : "\uE734";
    public string FavoriteButtonToolTip => _isCurrentPageFavorited ? "현재 페이지 즐겨찾기 해제" : "현재 페이지 즐겨찾기 추가";

    private Account? _selectedAccount;

    public Account? SelectedAccount
    {
        get => _selectedAccount;
        set => SetProperty(ref _selectedAccount, value);
    }

    public WebViewPage()
    {
        InitializeComponent();
        _noticeView = new BrowserNoticeView(this);
        _noticeView.ReloadAccountsRequested += ReloadBrowserAccountsButton_Click;
        _noticeView.AccountSettingsRequested += OpenBrowserAccountSettingsButton_Click;
        _noticeView.ReloadFavoritesRequested += ReloadFavoritesButton_Click;
        _noticeView.ResetFavoritesRequested += ResetFavoritesButton_Click;
        BrowserChrome.AddHandler(UIElement.PointerPressedEvent,
            new Microsoft.UI.Xaml.Input.PointerEventHandler(BrowserChrome_PointerPressed), handledEventsToo: true);
        Favorites.CollectionChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(FavoritesVisibility));
            UpdateFavoriteButtonState();
        };
    }

    private void ApplyAccounts(IEnumerable<Account> accounts)
    {
        bool loggedIn = false;
        string loggedInId = string.Empty;
        if (_webviewManager is not null && _webviewManager.LoggedIn)
        {
            loggedIn = true;
            loggedInId = _webviewManager.LoggedInMemberId;
        }

        Account? selectedAccount = null;
        Accounts.Clear();
        foreach (Account account in accounts)
        {
            Accounts.Add(account);
            if (loggedIn && LoginIdComparer.EqualsForComparison(account.Id, loggedInId))
                selectedAccount = account;
        }

        _suppressUserSelectionChanged = true;
        SelectedAccount = selectedAccount;
        _suppressUserSelectionChanged = false;
    }

    /// <summary>
    /// 페이지 생성 시 창이 소유한 브라우저 세션의 상태 표시를 연결합니다.
    /// </summary>
    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);

        MainWindow? window = e.Parameter as MainWindow ?? App.CurrentWindow as MainWindow;
        EnsureInitialized(window);
    }

    /// <summary>
    /// Browser 섹션이 다시 보일 때 계정과 즐겨찾기 목록을 최신 상태로 동기화합니다.
    /// </summary>
    internal async Task OnShellActivatedAsync(MainWindow? window)
    {
        _browserLoginFeedbackActive = true;
        EnsureInitialized(window ?? _shellWindow ?? App.CurrentWindow as MainWindow);
        await LoadAccountsAsync();
        await LoadFavoritesAsync();
        SyncSelectedAccountToLoggedInState();
    }

    /// <summary>
    /// Browser 섹션이 숨겨질 때 로그인 팁과 늦게 도착하는 안내를 정리합니다.
    /// </summary>
    internal void OnShellDeactivated()
    {
        _browserLoginFeedbackActive = false;
        ClearBrowserLoginNotice();
    }

    private void OnLoggedInChanged(object? sender, EventArgs e)
    {
        SyncSelectedAccountToLoggedInState();
        if (_webviewManager?.LoggedIn == true)
            ClearBrowserLoginNotice();
    }

    public void Dispose()
    {
        _browserLoginFeedbackActive = false;
        ClearBrowserLoginNotice();
        if (_shellWindow is not null)
            _shellWindow.GameLaunchCoordinator.PropertyChanged -= OnLaunchStateChanged;
        Bindings.StopTracking();
        if (_webviewManager is not null)
        {
            _webviewManager.AddressState.PropertyChanged -= OnAddressStateChanged;
            _webviewManager.SourceChanged -= OnSourceChanged;
            _webviewManager.LoggedInChanged -= OnLoggedInChanged;
            _webviewManager = null;
        }
    }

    /// <summary>
    /// WebViewManager와 창 연결을 한 번만 초기화합니다.
    /// </summary>
    private void EnsureInitialized(MainWindow? window)
    {
        if (_initialized || window is null)
            return;

        _initialized = true;
        _shellWindow = window;
        window.GameLaunchCoordinator.PropertyChanged += OnLaunchStateChanged;
        _webviewManager = window.WebViewManager;
        _webviewManager.AddressState.PropertyChanged += OnAddressStateChanged;
        _webviewManager.SourceChanged += OnSourceChanged;
        _webviewManager.LoggedInChanged += OnLoggedInChanged;
        TextBox_Search.Text = _committedUrlText = _webviewManager.AddressState.Address;
        Bindings.Update();
    }

    public static Visibility VisibleIf(bool value) => value ? Visibility.Visible : Visibility.Collapsed;

    private void OnAddressStateChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(BrowserAddressState.Address) || _webviewManager is null) return;
        _committedUrlText = _webviewManager.AddressState.Address;
        // 탐색 중에도 사용자가 편집 중인 주소는 덮어쓰지 않습니다.
        if (!_isUserEditing) TextBox_Search.Text = _committedUrlText;
    }

    private void OnLaunchStateChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(GameLaunchCoordinator.CanLogin))
        {
            OnPropertyChanged(nameof(CanSelectAccount));
            OnPropertyChanged(nameof(CanUseBrowser));
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    private bool SetProperty<T>(ref T storage, T value, [CallerMemberName] string? propertyName = null)
    {
        if (Equals(storage, value))
            return false;

        storage = value;
        OnPropertyChanged(propertyName);
        return true;
    }
    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }

    private void Button_WebPreview_Back_Click(object sender, RoutedEventArgs e)
    {
        if (_webviewManager is not null && _webviewManager.CanGoBack)
        {
            _webviewManager.GoBack();
        }
    }

    private void Button_WebPreview_Forward_Click(object sender, RoutedEventArgs e)
    {
        if (_webviewManager is not null && _webviewManager.CanGoForward)
        {
            _webviewManager.GoForward();
        }
    }

    private void Button_WebPreview_Refresh_Click(object sender, RoutedEventArgs e)
    {
        _webviewManager?.Refresh();
    }

    private void Button_WebPreview_Home_Click(object sender, RoutedEventArgs e)
    {
        _webviewManager?.GoHome();
    }

    private async void Button_Favorite_Click(object sender, RoutedEventArgs e)
        => await SafeExecution.RunHandledAsync(ToggleCurrentFavoriteAsync, "BrowserPage.ToggleFavorite");

    private async void Button_WebPreview_LaunchExternal_Click(object sender, RoutedEventArgs e)
    {
        Uri? targetUri = WebView.Source;
        if (targetUri is null)
            return;

        await Launcher.LaunchUriAsync(targetUri);
    }

    private async void ComboBox_Account_SelectionChanged(object sender, SelectionChangedEventArgs e)
        => await SafeExecution.RunHandledAsync(LoginSelectedAccountAsync, "BrowserPage.LoginSelectedAccount");

    private async Task LoginSelectedAccountAsync()
    {
        if (_suppressUserSelectionChanged)
            return;

        if (ComboBox_Account.SelectedItem is Account account)
            await LoginAccountAsync(account);
    }

    internal async Task LoginAccountAsync(Account account)
    {
        if (_isBrowserAccountsLoading || _hasBrowserAccountsLoadFailure)
        {
            if (_hasBrowserAccountsLoadFailure)
                BrowserAccountsInfoBar.IsOpen = true;
            SyncSelectedAccountToLoggedInState();
            return;
        }
        if (_webviewManager is null || !CanSelectAccount)
            return;

        Account? browserAccount = Accounts.FirstOrDefault(candidate =>
            LoginIdComparer.EqualsForComparison(candidate.Id, account.Id));
        if (browserAccount is null)
            return;

        _suppressUserSelectionChanged = true;
        SelectedAccount = browserAccount;
        _suppressUserSelectionChanged = false;

        ClearBrowserLoginNotice();
        int feedbackGeneration = _browserLoginFeedbackGeneration;
        TryLoginResult result = await _webviewManager.TryLogin(browserAccount.Id);
        if (feedbackGeneration != _browserLoginFeedbackGeneration || !_browserLoginFeedbackActive)
            return;
        if (result == TryLoginResult.NotFoundPw)
        {
            SyncSelectedAccountToLoggedInState();
            ShowBrowserLoginNotice(
                "비밀번호가 필요합니다",
                $"계정 '{browserAccount.DisplayNickname}'의 저장된 비밀번호를 찾지 못했습니다. 계정 설정에서 비밀번호를 다시 입력해 주세요.", false);
        }
        else if (result == TryLoginResult.VaultUnavailable)
        {
            SyncSelectedAccountToLoggedInState();
            ShowBrowserLoginNotice("비밀번호를 불러오지 못했습니다",
                "Windows 자격 증명 저장소에 접근하지 못해 로그인하지 못했습니다. 계정 설정에서 확인하거나 해결 방법을 확인한 후 다시 시도해 주세요.", true);
        }
        else if (result == TryLoginResult.SessionUnverified)
        {
            SyncSelectedAccountToLoggedInState();
            ShowBrowserLoginNotice("로그인 상태를 확인하지 못했습니다",
                "거상 홈페이지에서 선택한 계정의 로그인 상태를 확인한 뒤 다시 시도해 주세요.", false);
        }
    }

    private string _committedUrlText = "";   // 마지막으로 “확정된” 주소창 텍스트(ESC 복구용)
    private bool _isUserEditing;             // 사용자가 편집 중인지(탭 이동/네비게이션 갱신과 구분)
    private void TextBox_Search_KeyDown(object sender, Microsoft.UI.Xaml.Input.KeyRoutedEventArgs e)
    {
        // Ctrl+L (주소창 포커스) — 필요하면 Page/Window 레벨에서 처리 권장
        if ((e.Key == VirtualKey.L) && (Microsoft.UI.Input.InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Control).HasFlag(Windows.UI.Core.CoreVirtualKeyStates.Down)))
        {
            e.Handled = true;
            TextBox_Search.Focus(FocusState.Programmatic);
            TextBox_Search.SelectAll();
            return;
        }

        if (e.Key == VirtualKey.Escape)
        {
            e.Handled = true;
            TextBox_Search.Text = _committedUrlText;
            TextBox_Search.SelectAll();
            return;
        }

        if (e.Key == VirtualKey.Enter)
        {
            e.Handled = true;
            CommitNavigateFromAddressBar();
            return;
        }
    }

    private void TextBox_Search_GotFocus(object sender, RoutedEventArgs e)
    {
        _isUserEditing = true;
        TextBox_Search.SelectAll();
    }

    private void TextBox_Search_LostFocus(object sender, RoutedEventArgs e)
    {
        _isUserEditing = false;

        // 포커스 빠지면 브라우저처럼 “현재 페이지 URL”로 정리해서 보여주기
        if (!string.IsNullOrWhiteSpace(_committedUrlText))
            TextBox_Search.Text = _committedUrlText;
    }

    private static Uri? BuildTargetUri(string input)
        => BrowserAddressResolver.Resolve(input, AppDataManager.BrowserSearchProvider);

    private void CommitNavigateFromAddressBar()
    {
        string raw = (TextBox_Search.Text ?? "").Trim();
        if (raw.Length == 0)
            return;

        Uri? target = BuildTargetUri(raw);
        if (target is null)
            return;

        _committedUrlText = target.AbsoluteUri;
        _isUserEditing = false;

        _webviewManager?.Navigate(target);
        _ = WebView.Focus(FocusState.Programmatic);
    }

    /// <summary>
    /// 즐겨찾기 저장 후보를 생성할 독립 스냅샷을 만듭니다.
    /// </summary>

    private List<BrowserFavorite> SnapshotFavorites()
    {
        List<BrowserFavorite> snapshot = [];
        foreach (BrowserFavorite favorite in Favorites)
            snapshot.Add(new BrowserFavorite(favorite.Name, favorite.Url, favorite.FaviconUrl));

        return snapshot;
    }

    private void ReplaceFavorites(IList<BrowserFavorite> favorites)
    {
        Favorites.Clear();
        foreach (BrowserFavorite favorite in favorites)
            Favorites.Add(new BrowserFavorite(favorite.Name, favorite.Url, favorite.FaviconUrl));
    }
    private BrowserFavorite? FindFavoriteByUrl(string absoluteUrl)
    {
        for (int i = 0; i < Favorites.Count; i++)
        {
            BrowserFavorite favorite = Favorites[i];
            if (string.Equals(favorite.Url, absoluteUrl, StringComparison.OrdinalIgnoreCase))
                return favorite;
        }

        return null;
    }

    private void UpdateFavoriteButtonState()
    {
        Uri? currentUri = GetCurrentPageUri();
        bool isFavorited = currentUri is not null && FindFavoriteByUrl(currentUri.AbsoluteUri) is not null;
        if (_isCurrentPageFavorited == isFavorited)
            return;

        _isCurrentPageFavorited = isFavorited;
        OnPropertyChanged(nameof(FavoriteButtonGlyph));
        OnPropertyChanged(nameof(FavoriteButtonToolTip));
    }

    private Uri? GetCurrentPageUri()
    {
        if (WebView.Source is Uri source && IsBrowsableUri(source))
            return source;

        return TryCreateBrowsableUri(_committedUrlText, out Uri? targetUri) ? targetUri : null;
    }

    private string GetSuggestedFavoriteName(Uri currentUri)
    {
        string title = WebView.CoreWebView2?.DocumentTitle?.Trim() ?? string.Empty;
        if (title.Length != 0)
            return title;

        return currentUri.Host.Length != 0 ? currentUri.Host : currentUri.AbsoluteUri;
    }

    /// <summary>
    /// 현재 페이지의 favicon을 PNG로 캐시하고, 표시용 로컬 URI를 반환합니다.
    /// </summary>
    private async Task<string> CaptureCurrentPageFaviconAsync(Uri currentUri)
    {
        CoreWebView2? core = WebView.CoreWebView2;
        if (core is null)
            return string.Empty;

        try
        {
            using IRandomAccessStream faviconStream = await core.GetFaviconAsync(CoreWebView2FaviconImageFormat.Png);
            using IInputStream inputStream = faviconStream.GetInputStreamAt(0);
            using DataReader reader = new(inputStream);
            await reader.LoadAsync((uint)faviconStream.Size);
            byte[] bytes = new byte[faviconStream.Size];
            reader.ReadBytes(bytes);
            if (bytes.Length == 0)
                return string.Empty;

            return await SaveFavoriteFaviconAsync(currentUri, bytes);
        }
        catch
        {
            return string.Empty;
        }
    }

    private static bool TryCreateBrowsableUri(string? raw, out Uri? uri)
    {
        if (Uri.TryCreate(raw, UriKind.Absolute, out Uri? parsed) && IsBrowsableUri(parsed))
        {
            uri = parsed;
            return true;
        }

        uri = null;
        return false;
    }

    private static bool IsBrowsableUri(Uri? uri)
        => uri is not null && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);

    private void OnSourceChanged(CoreWebView2 sender, CoreWebView2SourceChangedEventArgs args)
    {
        // 사용자가 주소창을 편집 중이면 덮어쓰지 않음
        if (_isUserEditing)
            return;

        // 실제 URL 반영 (WebView2 기준)
        string url = sender.Source;
        _committedUrlText = url;
        TextBox_Search.Text = url;
        UpdateFavoriteButtonState();
        _ = RefreshCurrentFavoriteFaviconAsync();
    }

    /// <summary>
    /// 현재 페이지가 즐겨찾기인 경우, 원격 favicon URL을 로컬 PNG 캐시로 교체합니다.
    /// </summary>
    private async Task RefreshCurrentFavoriteFaviconAsync()
    {
        await _favoriteMutationGate.WaitAsync();
        try
        {
            if (!_favoritesLoaded)
                return;
            Uri? currentUri = GetCurrentPageUri();
            if (currentUri is null)
                return;

            BrowserFavorite? existingFavorite = FindFavoriteByUrl(currentUri.AbsoluteUri);
            if (existingFavorite is null || IsCachedFaviconUrl(existingFavorite.FaviconUrl))
                return;

            string cachedFaviconUrl = await CaptureCurrentPageFaviconAsync(currentUri);
            if (string.IsNullOrWhiteSpace(cachedFaviconUrl))
                return;

            int existingIndex = Favorites.IndexOf(existingFavorite);
            if (existingIndex < 0)
                return;

            List<BrowserFavorite> candidate = SnapshotFavorites();
            candidate[existingIndex].FaviconUrl = cachedFaviconUrl;
            if (await PersistFavoritesAsync(candidate, quiet: true))
            {
                existingFavorite.FaviconUrl = cachedFaviconUrl;
                foreach (var view in _favoriteViews.Where(view => view.Favorite == existingFavorite))
                    view.RefreshDisplay();
            }
        }
        catch (Exception ex)
        {
            App.ExceptionHandler.RecordRecoverable(ex, "BrowserPage.RefreshFavoriteFavicon");
        }
        finally { _favoriteMutationGate.Release(); }
    }

    private static bool IsCachedFaviconUrl(string? faviconUrl)
        => !string.IsNullOrWhiteSpace(faviconUrl)
           && faviconUrl.StartsWith("ms-appdata:///local/" + FavoriteFaviconFolderName + "/", StringComparison.OrdinalIgnoreCase);

    private static string BuildFavoriteFaviconFileName(Uri pageUri)
    {
        byte[] hashBytes = SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(pageUri.AbsoluteUri));
        return $"{Convert.ToHexString(hashBytes).ToLowerInvariant()}.png";
    }

    private static async Task<string> SaveFavoriteFaviconAsync(Uri pageUri, byte[] bytes)
    {
        StorageFolder folder = await ApplicationData.Current.LocalFolder.CreateFolderAsync(
            FavoriteFaviconFolderName,
            CreationCollisionOption.OpenIfExists);

        string fileName = BuildFavoriteFaviconFileName(pageUri);
        StorageFile file = await folder.CreateFileAsync(fileName, CreationCollisionOption.ReplaceExisting);
        await FileIO.WriteBytesAsync(file, bytes);
        return $"ms-appdata:///local/{FavoriteFaviconFolderName}/{fileName}";
    }

    private static async Task DeleteFavoriteFaviconFileIfNeededAsync(BrowserFavorite favorite)
    {
        if (!IsCachedFaviconUrl(favorite.FaviconUrl))
            return;

        if (!Uri.TryCreate(favorite.Url, UriKind.Absolute, out Uri? pageUri))
            return;

        try
        {
            StorageFolder? folder = await ApplicationData.Current.LocalFolder.TryGetItemAsync(FavoriteFaviconFolderName) as StorageFolder;
            if (folder is null)
                return;

            string fileName = BuildFavoriteFaviconFileName(pageUri);
            IStorageItem? item = await folder.TryGetItemAsync(fileName);
            if (item is StorageFile file)
                await file.DeleteAsync();
        }
        catch
        {
            // placeholder fallback is sufficient when cache cleanup fails
        }
    }


    /// <summary>
    /// 현재 로그인 상태에 맞춰 계정 콤보박스 선택만 다시 맞춥니다.
    /// </summary>
    private void SyncSelectedAccountToLoggedInState()
    {
        bool loggedIn = _webviewManager is not null && _webviewManager.LoggedIn;
        string loggedInId = loggedIn ? _webviewManager!.LoggedInMemberId : string.Empty;
        Account? selectedAccount = null;

        if (loggedIn)
        {
            foreach (Account account in Accounts)
            {
                if (LoginIdComparer.EqualsForComparison(account.Id, loggedInId))
                {
                    selectedAccount = account;
                    break;
                }
            }
        }

        _suppressUserSelectionChanged = true;
        SelectedAccount = selectedAccount;
        _suppressUserSelectionChanged = false;
    }


    /// <summary>
    /// AppData 로드 실패의 작업 정보와 원본 예외를 진단 기록에 보존합니다.
    /// </summary>
    private static Exception BuildAppDataLoadException(string dataName, AppDataManager.AppDataOperationResult result)
    {
        return new InvalidOperationException(
            $"{dataName}을(를) 불러오지 못했습니다. Operation={result.Operation}, Target={result.Target}, ErrorKind={result.ErrorKind}",
            result.Exception);
    }
}
