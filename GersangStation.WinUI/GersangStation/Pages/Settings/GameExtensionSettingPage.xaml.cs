using CommunityToolkit.WinUI.Controls;
using Core;
using Core.Models;
using GersangStation.Diagnostics;
using GersangStation.Services;
using GersangStation.Shared.Input;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using System;
using System.Threading;
using Windows.System;
using WindowSwitchService = GersangStation.Services.WindowSwitchService;

namespace GersangStation.Main.Setting;

public sealed partial class GameExtensionSettingPage : Page
{
    private bool _isInitializing;
    private bool _mouseConfinementClientsLoaded;
    private bool _excludedClientSelectorLoaded;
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
        bool isAdmin = App.IsRunningAsAdministrator;
        ToggleSwitch_MouseConfinement.IsOn = isAdmin && AppDataManager.IsMouseConfinementEnabled;
        ToggleSwitch_MouseConfinement.IsEnabled = isAdmin;
        ToggleSwitch_WindowSwitching.IsOn = isAdmin && AppDataManager.IsWindowSwitchingEnabled;
        ToggleSwitch_WindowSwitching.IsEnabled = isAdmin;
        Panel_ClipMouseAdminWarning.Visibility = isAdmin ? Visibility.Collapsed : Visibility.Visible;
        Panel_WindowSwitchAdminWarning.Visibility = isAdmin ? Visibility.Collapsed : Visibility.Visible;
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
        SettingsExpander_MouseConfinement.IsExpanded = ToggleSwitch_MouseConfinement.IsOn;
        SettingsExpander_WindowSwitching.IsExpanded = ToggleSwitch_WindowSwitching.IsOn;
        RefreshWindowSwitchOptions();
        RestoreConfinementOffsets(AppDataManager.MouseConfinementOffsetPreferences);
        InitializeGameWindowPlacement();
        _isInitializing = false;
    }

    private void GameExtensionSelector_Loaded(object sender, RoutedEventArgs e)
    {
        var selector = (Segmented)sender;
        selector.Loaded -= GameExtensionSelector_Loaded;
        // Segmented resets its selection when its template is first applied.
        selector.ApplyTemplate();
        selector.SelectedItem = MouseConfinementSection;
        selector.SelectionChanged += GameExtensionSelector_SelectionChanged;
    }

    private void GameExtensionSelector_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        var selector = (Segmented)sender;
        if (selector.SelectedItem is not SegmentedItem selectedSection)
        {
            selector.SelectedItem = e.RemovedItems.Count > 0 ? e.RemovedItems[0] : MouseConfinementSection;
            return;
        }

        bool showWindowSwitching = selectedSection == WindowSwitchingSection;
        bool showWindowPlacement = selectedSection == GameWindowPlacementSection;
        if (!showWindowSwitching)
            _captureCancellation?.Cancel();
        if (!showWindowPlacement)
            DismissGameWindowPlacementTip();

        SettingsExpander_MouseConfinement.Visibility =
            selectedSection == MouseConfinementSection ? Visibility.Visible : Visibility.Collapsed;
        SettingsExpander_WindowSwitching.Visibility = showWindowSwitching ? Visibility.Visible : Visibility.Collapsed;
        SettingsExpander_GameWindowPlacement.Visibility = showWindowPlacement ? Visibility.Visible : Visibility.Collapsed;

        if (showWindowPlacement)
            QueueGameWindowPlacementLoadError();
    }

    /// <summary>
    /// 초기 바인딩이 끝난 뒤 사용자가 토글을 바꾸면 마우스 가두기 활성화 상태를 저장합니다.
    /// </summary>
    private void ToggleSwitch_MouseConfinement_Toggled(object sender, RoutedEventArgs e)
    {
        if (_isInitializing)
            return;

        bool isOn = ToggleSwitch_MouseConfinement.IsOn;
        AppDataManager.IsMouseConfinementEnabled = isOn;
        if (isOn)
            SettingsExpander_MouseConfinement.IsExpanded = true;
    }

    /// <summary>
    /// 초기 바인딩이 끝난 뒤 사용자가 토글을 바꾸면 창 전환 활성화 상태를 저장합니다.
    /// </summary>
    private void ToggleSwitch_WindowSwitching_Toggled(object sender, RoutedEventArgs e)
    {
        if (_isInitializing)
            return;

        bool isOn = ToggleSwitch_WindowSwitching.IsOn;
        AppDataManager.IsWindowSwitchingEnabled = isOn;
        if (isOn)
            SettingsExpander_WindowSwitching.IsExpanded = true;
        RefreshWindowSwitchOptions();
    }

    private void MouseConfinementClients_Loaded(object sender, RoutedEventArgs e)
        => RestoreMouseConfinementClientSelection(AppDataManager.MouseConfinementClients);

    private void RestoreMouseConfinementClientSelection(int clients)
    {
        _mouseConfinementClientsLoaded = false;
        // Applying the Segmented template can reset its selection.
        var segmented = Segmented_MouseConfinementClients;
        segmented.ApplyTemplate();
        segmented.SelectedItems.Clear();
        for (int index = 0; index < segmented.Items.Count; index++)
        {
            if ((clients & (1 << index)) != 0)
                segmented.SelectedItems.Add(segmented.Items[index]);
        }
        _mouseConfinementClientsLoaded = true;
    }

    private void MouseConfinementClients_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_mouseConfinementClientsLoaded || !App.IsRunningAsAdministrator)
            return;

        var segmented = Segmented_MouseConfinementClients;
        int clients = 0;
        for (int index = 0; index < segmented.Items.Count; index++)
        {
            if (segmented.SelectedItems.Contains(segmented.Items[index]))
                clients |= 1 << index;
        }

        int previous = AppDataManager.MouseConfinementClients;
        try
        {
            AppDataManager.MouseConfinementClients = clients;
        }
        catch (Exception ex)
        {
            RestoreMouseConfinementClientSelection(previous);
            _ = App.ExceptionHandler.ShowRecoverableAsync(ex, "GameExtensionSettingPage.SaveMouseConfinementClients");
        }
    }

    private void RefreshWindowSwitchOptions()
    {
        bool canEdit = ToggleSwitch_WindowSwitching.IsOn && _windowSwitchSettings is not null;
        Card_GameForegroundOnly.IsEnabled = canEdit;
        Card_WindowSwitchMode.IsEnabled = canEdit;
        Card_CycleHotkey.IsEnabled = canEdit;
        Card_ExcludeMinimized.IsEnabled = canEdit;
        Card_ExcludedClient.IsEnabled = canEdit;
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
        ToggleSwitch_ExcludeMinimized.IsOn = settings.ExcludeMinimized;
        if (_excludedClientSelectorLoaded)
            RestoreExcludedClientSelection(settings.ExcludedClientsMask);
        _updatingWindowSwitchControls = false;
        Card_CycleHotkey.Visibility = Card_ExcludeMinimized.Visibility = Card_ExcludedClient.Visibility =
            direct ? Visibility.Collapsed : Visibility.Visible;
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

    private void ToggleSwitch_ExcludeMinimized_Toggled(object sender, RoutedEventArgs e)
    {
        if (_updatingWindowSwitchControls || _windowSwitchSettings is not { Mode: WindowSwitchMode.Cycle } settings ||
            settings.ExcludeMinimized == ToggleSwitch_ExcludeMinimized.IsOn)
            return;

        ApplyWindowSwitchOption(settings with { ExcludeMinimized = ToggleSwitch_ExcludeMinimized.IsOn });
    }

    private void ExcludedClient_Loaded(object sender, RoutedEventArgs e)
    {
        // Applying the Segmented template can reset a selection set before loading.
        _excludedClientSelectorLoaded = false;
        Segmented_ExcludedClient.ApplyTemplate();
        _excludedClientSelectorLoaded = true;
        RefreshWindowSwitchOptions();
    }

    private void RestoreExcludedClientSelection(int mask)
    {
        var segmented = Segmented_ExcludedClient;
        for (int index = 0; index < segmented.Items.Count; index++)
        {
            var item = (SegmentedItem)segmented.Items[index];
            bool selected = (mask & (1 << index)) != 0;
            bool wasSelected = segmented.SelectedItems.Contains(item);
            if (selected && !wasSelected)
                segmented.SelectedItems.Add(item);
            else if (!selected && wasSelected)
                segmented.SelectedItems.Remove(item);

            AutomationProperties.SetItemStatus(item, selected ? "선택됨" : "선택 안 됨");
        }
    }

    private void ExcludedClient_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_excludedClientSelectorLoaded || _updatingWindowSwitchControls ||
            _windowSwitchSettings is not { Mode: WindowSwitchMode.Cycle } settings)
            return;

        var segmented = Segmented_ExcludedClient;
        int mask = 0;
        for (int index = 0; index < segmented.Items.Count; index++)
        {
            if (segmented.SelectedItems.Contains(segmented.Items[index]))
                mask |= 1 << index;
        }

        if (!WindowSwitchSettings.IsValidExcludedClientsMask(mask))
        {
            RefreshWindowSwitchOptions();
            return;
        }

        if (settings.ExcludedClientsMask != mask)
            ApplyWindowSwitchOption(settings with { ExcludedClientsMask = mask });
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

    private async void WindowSwitchHelp_Click(object sender, RoutedEventArgs e)
    {
        await SafeExecution.RunHandledAsync(async () =>
        {
            if (!App.LinkManager.TryGetUrl(AppLinkKeys.HelpWindowSwitch, out string url) ||
                !await Launcher.LaunchUriAsync(new Uri(url)))
                throw new InvalidOperationException("창 전환 도움말을 외부 브라우저에서 열지 못했습니다.");
        }, "GameExtensionSettingPage.OpenWindowSwitchHelp");
    }

    private async void RestartAsAdministratorButton_Click(object sender, RoutedEventArgs e)
    {
        if (App.IsRunningAsAdministrator || App.CurrentWindow is not MainWindow mainWindow ||
            sender is not HyperlinkButton { IsEnabled: true } button)
        {
            return;
        }

        button.IsEnabled = false;
        try
        {
            await SafeExecution.RunHandledAsync(mainWindow.RestartAsAdministratorAsync, "GameExtensionSettingPage.RestartAsAdministrator");
        }
        finally
        {
            button.IsEnabled = true;
        }
    }
}
