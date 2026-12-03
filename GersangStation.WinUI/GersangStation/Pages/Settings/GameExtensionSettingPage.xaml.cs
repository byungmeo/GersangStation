using Core;
using Core.Models;
using GersangStation.Diagnostics;
using GersangStation.Services;
using GersangStation.Shared.Input;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml;
using System;
using System.ComponentModel;
using System.Linq;
using System.Threading;
using Windows.System;
using WindowSwitchService = GersangStation.Services.WindowSwitchService;

namespace GersangStation.Main.Setting;

public sealed partial class GameExtensionSettingPage : Page
{
    private bool _isInitializing;
    private bool _updatingWindowSwitchControls;
    private WindowSwitchSettings? _windowSwitchSettings;
    private CancellationTokenSource? _captureCancellation;

    /// <summary>
    /// 저장된 부가기능 활성화 상태와 관리자 권한 제한을 토글 초기값에 반영합니다.
    /// </summary>
    public GameExtensionSettingPage()
    {
        InitializeComponent();
        _isInitializing = true;
        ToggleSwitch_MouseConfinement.IsOn = App.IsRunningAsAdministrator && AppDataManager.IsMouseConfinementEnabled;
        ToggleSwitch_MouseConfinement.IsEnabled = App.IsRunningAsAdministrator;
        ToggleSwitch_WindowSwitching.IsOn = App.IsRunningAsAdministrator && AppDataManager.IsWindowSwitchingEnabled;
        ToggleSwitch_WindowSwitching.IsEnabled = App.IsRunningAsAdministrator;
        try
        {
            _windowSwitchSettings = AppDataManager.WindowSwitchPreferences;
        }
        catch (Exception ex)
        {
            TextBlock_WindowSwitchError.Text = "저장된 창 전환 설정을 불러오지 못했습니다.";
            TextBlock_WindowSwitchError.Visibility = Visibility.Visible;
            App.ExceptionHandler.RecordRecoverable(ex, "GameExtensionSettingPage.LoadWindowSwitchPreferences");
        }
        Unloaded += (_, _) => _captureCancellation?.Cancel();
        UpdateClipMouseUiState();
        UpdateWindowSwitchUiState();
        _isInitializing = false;
    }

    /// <summary>
    /// 초기 바인딩이 끝난 뒤 사용자가 토글을 바꾸면 마우스 가두기 활성화 상태를 저장합니다.
    /// </summary>
    private void ToggleSwitch_MouseConfinement_Toggled(object sender, RoutedEventArgs e)
    {
        if (_isInitializing)
            return;

        AppDataManager.IsMouseConfinementEnabled = ToggleSwitch_MouseConfinement.IsOn;
        UpdateClipMouseUiState();
    }

    /// <summary>
    /// 초기 바인딩이 끝난 뒤 사용자가 토글을 바꾸면 창 전환 활성화 상태를 저장합니다.
    /// </summary>
    private void ToggleSwitch_WindowSwitching_Toggled(object sender, RoutedEventArgs e)
    {
        if (_isInitializing)
            return;

        AppDataManager.IsWindowSwitchingEnabled = ToggleSwitch_WindowSwitching.IsOn;
        UpdateWindowSwitchUiState();
    }

    /// <summary>
    /// 관리자 권한 경고를 갱신하고 토글 상태에 맞춰 종속 항목을 펼치거나 접습니다.
    /// </summary>
    private void UpdateClipMouseUiState()
    {
        bool isAdmin = App.IsRunningAsAdministrator;
        bool isClipMouseOn = ToggleSwitch_MouseConfinement.IsOn;

        Panel_ClipMouseAdminWarning.Visibility = isAdmin ? Visibility.Collapsed : Visibility.Visible;
        SettingsExpander_MouseConfinement.IsExpanded = isClipMouseOn;
    }

    /// <summary>
    /// 관리자 권한 경고를 갱신하고 토글 상태에 맞춰 창 전환 종속 항목을 펼치거나 접습니다.
    /// </summary>
    private void UpdateWindowSwitchUiState()
    {
        bool isAdmin = App.IsRunningAsAdministrator;
        bool isWindowSwitchOn = ToggleSwitch_WindowSwitching.IsOn;

        Panel_WindowSwitchAdminWarning.Visibility = isAdmin ? Visibility.Collapsed : Visibility.Visible;
        SettingsExpander_WindowSwitching.IsExpanded = isWindowSwitchOn;
        RefreshWindowSwitchOptions();
    }

    private void RefreshWindowSwitchOptions()
    {
        bool canEdit = ToggleSwitch_WindowSwitching.IsOn && _windowSwitchSettings is not null;
        Card_GameForegroundOnly.IsEnabled = canEdit;
        Card_WindowSwitchMode.IsEnabled = canEdit;
        Card_CycleHotkey.IsEnabled = canEdit;
        Card_Client1Hotkey.IsEnabled = canEdit;
        Card_Client2Hotkey.IsEnabled = canEdit;
        Card_Client3Hotkey.IsEnabled = canEdit;
        if (_windowSwitchSettings is not { } settings)
            return;

        bool direct = settings.Mode == WindowSwitchMode.Direct;
        Card_WindowSwitchMode.Description = direct
            ? "1,2,3클라 게임 창 각각에 단축키를 설정하여 자유롭게 전환합니다."
            : "하나의 단축키로 최대 3개의 게임 창을 순서대로 전환합니다.";
        _updatingWindowSwitchControls = true;
        ToggleSwitch_GameForegroundOnly.IsOn = settings.GameForegroundOnly;
        ComboBox_WindowSwitchMode.SelectedIndex = direct ? 1 : 0;
        _updatingWindowSwitchControls = false;
        Card_CycleHotkey.Visibility = direct ? Visibility.Collapsed : Visibility.Visible;
        Card_Client1Hotkey.Visibility = Card_Client2Hotkey.Visibility = Card_Client3Hotkey.Visibility =
            direct ? Visibility.Visible : Visibility.Collapsed;
        Card_CycleHotkey.Description = settings.CycleHotkey.ToString();
        Card_Client1Hotkey.Description = settings.Client1Hotkey.ToString();
        Card_Client2Hotkey.Description = settings.Client2Hotkey.ToString();
        Card_Client3Hotkey.Description = settings.Client3Hotkey.ToString();
    }

    private void ToggleSwitch_GameForegroundOnly_Toggled(object sender, RoutedEventArgs e)
    {
        if (_updatingWindowSwitchControls || _windowSwitchSettings is not { } settings ||
            settings.GameForegroundOnly == ToggleSwitch_GameForegroundOnly.IsOn)
        {
            return;
        }

        ApplyWindowSwitchOption(settings with { GameForegroundOnly = ToggleSwitch_GameForegroundOnly.IsOn });
    }

    private void ComboBox_WindowSwitchMode_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_updatingWindowSwitchControls || _windowSwitchSettings is not { } settings ||
            ComboBox_WindowSwitchMode.SelectedIndex is not (0 or 1))
        {
            return;
        }

        WindowSwitchMode mode = ComboBox_WindowSwitchMode.SelectedIndex == 0 ? WindowSwitchMode.Cycle : WindowSwitchMode.Direct;
        if (settings.Mode == mode)
            return;

        ApplyWindowSwitchOption(settings with { Mode = mode });
    }

    private void ApplyWindowSwitchOption(WindowSwitchSettings settings)
    {
        string? error = SaveWindowSwitchSettings(settings);
        TextBlock_WindowSwitchError.Text = error ?? string.Empty;
        TextBlock_WindowSwitchError.Visibility = error is null ? Visibility.Collapsed : Visibility.Visible;
        RefreshWindowSwitchOptions();
    }

    private async void ChangeHotkey_Click(object sender, RoutedEventArgs e)
    {
        if (_captureCancellation is not null || _windowSwitchSettings is not { } settings ||
            App.CurrentWindow is not MainWindow mainWindow || XamlRoot is not { } xamlRoot)
        {
            return;
        }

        int? clientIndex = sender is Button { Tag: string tag } && int.TryParse(tag, out int index) ? index : null;
        string title = clientIndex is int slot ? $"{slot + 1}번 클라이언트 단축키 변경" : "창 전환 단축키 변경";
        WindowSwitchService switchService = mainWindow.WindowSwitchService;

        await SafeExecution.RunHandledAsync(async () =>
        {
            using CancellationTokenSource cancellation = new();
            _captureCancellation = cancellation;
            try
            {
                WindowSwitchHotkeyDialog dialog = new(xamlRoot, switchService, title, hotkey =>
                {
                    WindowSwitchSettings updated = settings.WithHotkey(clientIndex, hotkey);
                    if (!updated.IsValid())
                        return "다른 클라이언트에 이미 지정된 단축키입니다.";
                    if (!switchService.TryCheckHotkey(hotkey, out int errorCode))
                    {
                        return errorCode == 1409
                            ? $"‘{hotkey}’은(는) Windows 또는 다른 앱에서 사용 중입니다."
                            : $"‘{hotkey}’ 조합을 등록할 수 없습니다. (Windows 오류 {errorCode})";
                    }
                    return SaveWindowSwitchSettings(updated);
                });

                try
                {
                    await dialog.ShowManagedAsync(cancellation.Token);
                }
                finally
                {
                    dialog.StopCapture();
                }

                RefreshWindowSwitchOptions();
            }
            finally
            {
                _captureCancellation = null;
            }
        }, "GameExtensionSettingPage.ChangeHotkey");
    }

    private string? SaveWindowSwitchSettings(WindowSwitchSettings settings)
    {
        try
        {
            AppDataManager.WindowSwitchPreferences = settings;
            _windowSwitchSettings = settings;
            return null;
        }
        catch (Exception ex)
        {
            App.ExceptionHandler.RecordRecoverable(ex, "GameExtensionSettingPage.SaveWindowSwitchPreferences");
            return "창 전환 설정을 저장하지 못했습니다.";
        }
    }

    private void MoveClientWindow_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string tag } || !int.TryParse(tag, out int slot) ||
            App.CurrentWindow is not MainWindow mainWindow)
        {
            return;
        }

        int? processId = mainWindow.GameStarter.ActiveClients.FirstOrDefault(client =>
            client.ClientIndex == slot && client.State == GameClientState.Running)?.GameProcessId;

        InfoBar_WindowMoveResult.Title = $"{slot + 1}번 클라이언트";
        if (processId is not int pid || !GameWindow.TryGetTopLevelWindow(pid, out nint window))
        {
            InfoBar_WindowMoveResult.Severity = InfoBarSeverity.Warning;
            InfoBar_WindowMoveResult.Message = "게임 창을 찾을 수 없습니다. 해당 클라이언트가 실행 중이고 창이 표시되어 있는지 확인하세요.";
        }
        else if (!GameWindow.TryRequestMove(window, 0, 0, out int errorCode))
        {
            App.ExceptionHandler.RecordRecoverable(new Win32Exception(errorCode),
                $"GameExtensionSettingPage.MoveClientWindow (slot {slot + 1}, PID {pid})");
            InfoBar_WindowMoveResult.Severity = InfoBarSeverity.Error;
            InfoBar_WindowMoveResult.Message = $"창을 이동할 수 없습니다. (Windows 오류 {errorCode})";
        }
        else
        {
            InfoBar_WindowMoveResult.Severity = InfoBarSeverity.Informational;
            InfoBar_WindowMoveResult.Message = "창을 (0, 0)으로 이동하도록 요청했습니다.";
        }

        InfoBar_WindowMoveResult.IsOpen = true;
    }

    /// <summary>
    /// 관리자 권한 도움말 링크를 기본 외부 브라우저에서 엽니다.
    /// </summary>
    private async void HyperlinkButton_ClipMouseAdminHelp_Click(object sender, RoutedEventArgs e)
    {
        await SafeExecution.RunHandledAsync(async () =>
        {
            if (!App.LinkManager.TryGetUrl(AppLinkKeys.HelpAdminClipMouse, out string url))
                throw new InvalidOperationException("관리자 권한 도움말 주소를 불러올 수 없습니다.");

            if (!await Launcher.LaunchUriAsync(new Uri(url)))
                throw new InvalidOperationException("기본 외부 브라우저에서 관리자 권한 도움말을 열지 못했습니다.");
        }, "GameExtensionSettingPage.OpenAdminHelpInExternalBrowser");
    }
}
