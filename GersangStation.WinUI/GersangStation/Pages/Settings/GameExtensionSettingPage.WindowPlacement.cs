using Core;
using GersangStation.Diagnostics;
using GersangStation.Shared.GameWindows;
using GersangStation.Shared.GameWindows.Placement;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using System;
using System.ComponentModel;
using System.Linq;
using WinRT.Interop;

namespace GersangStation.Main.Setting;

public sealed partial class GameExtensionSettingPage
{
    private bool _updatingGameWindowPlacement;
    private bool _autoMoveClientsLoaded;
    private bool _gameWindowPlacementLoadErrorPending;
    private GameWindowPlacementSettings? _gameWindowPlacementSettings;
    private GameWindowPlacementTip? _pendingGameWindowPlacementTip;
    private bool _closingGameWindowPlacementTip;

    private void InitializeGameWindowPlacement()
    {
        bool isAdmin = App.IsRunningAsAdministrator;
        Unloaded += (_, _) => DismissGameWindowPlacementTip();
        Panel_GameWindowPlacementAdminWarning.Visibility = isAdmin ? Visibility.Collapsed : Visibility.Visible;
        ToggleSwitch_GameWindowPlacement.IsEnabled = isAdmin;
        try
        {
            _gameWindowPlacementSettings = AppDataManager.GameWindowPlacementPreferences;
            RefreshGameWindowPlacementControls(_gameWindowPlacementSettings.Value);
            SettingsExpander_GameWindowPlacement.IsExpanded = ToggleSwitch_GameWindowPlacement.IsOn;
        }
        catch (Exception ex)
        {
            App.ExceptionHandler.RecordRecoverable(ex, "GameExtensionSettingPage.LoadGameWindowPlacement");
            ToggleSwitch_GameWindowPlacement.IsEnabled = false;
            SettingsExpander_GameWindowPlacement.IsExpanded = true;
            _gameWindowPlacementLoadErrorPending = true;
        }
    }

    private void QueueGameWindowPlacementLoadError()
    {
        if (!_gameWindowPlacementLoadErrorPending)
            return;

        DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, () => _ = SafeExecution.RunHandledAsync(() =>
        {
            if (!_gameWindowPlacementLoadErrorPending || !IsLoaded ||
                SettingsExpander_GameWindowPlacement.Visibility != Visibility.Visible)
                return;

            _gameWindowPlacementLoadErrorPending = false;
            ShowGameWindowPlacementResult(ToggleSwitch_GameWindowPlacement, "창 위치 저장",
                "저장된 창 위치 설정을 불러오지 못했습니다.", Symbol.Cancel);
        }, "GameExtensionSettingPage.ShowGameWindowPlacementLoadError"));
    }

    private void RefreshGameWindowPlacementControls(GameWindowPlacementSettings settings)
    {
        _updatingGameWindowPlacement = true;
        try
        {
            ToggleSwitch_GameWindowPlacement.IsOn = App.IsRunningAsAdministrator && settings.IsEnabled;
            ToggleSwitch_MoveGameWindowOnLaunch.IsOn = settings.MoveOnLaunch;
            if (_autoMoveClientsLoaded)
            {
                SetAutoMoveClientSelected(AutoMoveClient1, (settings.AutoMoveClients & 0b001) != 0);
                SetAutoMoveClientSelected(AutoMoveClient2, (settings.AutoMoveClients & 0b010) != 0);
                SetAutoMoveClientSelected(AutoMoveClient3, (settings.AutoMoveClients & 0b100) != 0);
            }

            RefreshAutoMoveAutomationStatus(settings.AutoMoveClients);
            Card_Client1Placement.Description = FormatPosition(settings.Client1);
            Card_Client2Placement.Description = FormatPosition(settings.Client2);
            Card_Client3Placement.Description = FormatPosition(settings.Client3);
        }
        finally
        {
            _updatingGameWindowPlacement = false;
        }
    }

    private void SetAutoMoveClientSelected(object item, bool selected)
    {
        var selectedItems = Segmented_GameWindowAutoMove.SelectedItems;
        if (!selected)
            selectedItems.Remove(item);
        else if (!selectedItems.Contains(item))
            selectedItems.Add(item);
    }

    private void GameWindowPlacementOption_Changed(object sender, RoutedEventArgs e)
    {
        if (_isInitializing || _updatingGameWindowPlacement || _gameWindowPlacementSettings is not { } current ||
            sender is not ToggleSwitch target)
            return;

        ApplyGameWindowPlacementOptions(target, current, current with
        {
            IsEnabled = ToggleSwitch_GameWindowPlacement.IsOn,
            MoveOnLaunch = ToggleSwitch_MoveGameWindowOnLaunch.IsOn
        });
    }

    private void AutoMoveClients_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_autoMoveClientsLoaded || _updatingGameWindowPlacement || _gameWindowPlacementSettings is not { } current)
            return;

        var selectedItems = Segmented_GameWindowAutoMove.SelectedItems;
        int clients = (selectedItems.Contains(AutoMoveClient1) ? 0b001 : 0) |
            (selectedItems.Contains(AutoMoveClient2) ? 0b010 : 0) | (selectedItems.Contains(AutoMoveClient3) ? 0b100 : 0);
        FrameworkElement target = (e.AddedItems.FirstOrDefault() ?? e.RemovedItems.FirstOrDefault()) as FrameworkElement
            ?? Segmented_GameWindowAutoMove;
        ApplyGameWindowPlacementOptions(target, current, current with { AutoMoveClients = clients });
    }

    private void AutoMoveClients_Loaded(object sender, RoutedEventArgs e)
    {
        // Segmented resets its selection when it applies its template for the first time.
        Segmented_GameWindowAutoMove.ApplyTemplate();
        _autoMoveClientsLoaded = true;
        if (_gameWindowPlacementSettings is { } settings)
            RefreshGameWindowPlacementControls(settings);
    }

    private void ApplyGameWindowPlacementOptions(FrameworkElement target, GameWindowPlacementSettings current, GameWindowPlacementSettings next)
    {
        if (!App.IsRunningAsAdministrator || next == current)
            return;

        if (TrySaveGameWindowPlacement(target, next, "창 위치 저장"))
        {
            RefreshAutoMoveAutomationStatus(next.AutoMoveClients);
            DismissGameWindowPlacementTip();
            if (next.IsEnabled && !current.IsEnabled)
                SettingsExpander_GameWindowPlacement.IsExpanded = true;
        }
        else
        {
            RefreshGameWindowPlacementControls(current);
            SettingsExpander_GameWindowPlacement.IsExpanded = true;
        }
    }

    private void RefreshAutoMoveAutomationStatus(int clients)
    {
        AutomationProperties.SetItemStatus(AutoMoveClient1, (clients & 0b001) != 0 ? "선택됨" : "선택 안 됨");
        AutomationProperties.SetItemStatus(AutoMoveClient2, (clients & 0b010) != 0 ? "선택됨" : "선택 안 됨");
        AutomationProperties.SetItemStatus(AutoMoveClient3, (clients & 0b100) != 0 ? "선택됨" : "선택 안 됨");
    }

    private void SaveClientWindow_Click(object sender, RoutedEventArgs e)
    {
        if (_gameWindowPlacementSettings is not { IsEnabled: true } settings || sender is not Button target ||
            !TryGetPlacementSlot(target, out MainWindow mainWindow, out int slot))
        {
            return;
        }

        int? pid = mainWindow.GameStarter.GetRunningClient(slot)?.GameProcessId;
        if (!TryGetPlacementWindow(target, slot, pid, out nint window))
            return;

        if (!GameWindow.TryGetPosition(window, out WindowPosition position, out int errorCode))
        {
            ReportGameWindowPlacementError(target, slot, pid, errorCode, "ReadClientPosition", "게임 창의 위치를 읽을 수 없습니다.");
            return;
        }

        GameWindowPlacementSettings updated = settings.WithPosition(slot, position);
        if (TrySaveGameWindowPlacement(target, updated, ClientTitle(slot)))
        {
            RefreshGameWindowPlacementControls(updated);
            ShowGameWindowPlacementResult(target, ClientTitle(slot), $"창 위치를 저장했습니다. {FormatPosition(position)}", Symbol.Accept);
        }
    }

    private void MoveClientWindow_Click(object sender, RoutedEventArgs e) => MoveClientWindow(sender, recover: false);

    private void RecoverClientWindow_Click(object sender, RoutedEventArgs e) => MoveClientWindow(sender, recover: true);

    private void MoveClientWindow(object sender, bool recover)
    {
        if (_gameWindowPlacementSettings is not { IsEnabled: true } settings || sender is not Button target ||
            !TryGetPlacementSlot(target, out MainWindow mainWindow, out int slot))
        {
            return;
        }

        if (recover && settings.GetPosition(slot) != default)
        {
            settings = settings.WithPosition(slot, default);
            if (!TrySaveGameWindowPlacement(target, settings, ClientTitle(slot)))
                return;

            RefreshGameWindowPlacementControls(settings);
        }

        if (mainWindow.GameStarter.GetRunningClient(slot)?.GameProcessId is not int pid)
        {
            DismissGameWindowPlacementTip();
            return;
        }

        if (!TryGetPlacementWindow(target, slot, pid, out nint window))
            return;

        WindowPosition position = settings.GetPosition(slot);
        if (recover && !GameWindow.TryGetPosition(WindowNative.GetWindowHandle(mainWindow), out position, out int readError))
        {
            ReportGameWindowPlacementError(target, slot, pid, readError, "ReadStationPosition", "앱 창의 위치를 읽을 수 없습니다.");
            return;
        }

        if (!GameWindow.TryRequestMove(window, position.X, position.Y, out int moveError))
        {
            ReportGameWindowPlacementError(target, slot, pid, moveError, "MoveClientWindow", "게임 창을 이동할 수 없습니다.");
            return;
        }

        string message = recover
            ? $"앱 창 위치 {FormatPosition(position)}로 이동을 요청했고 저장 좌표를 초기화했습니다."
            : $"저장한 위치 {FormatPosition(position)}로 이동을 요청했습니다.";
        ShowGameWindowPlacementResult(target, ClientTitle(slot), message, Symbol.Forward);
    }

    private static bool TryGetPlacementSlot(Button button, out MainWindow mainWindow, out int slot)
    {
        mainWindow = null!;
        slot = 0;
        if (!App.IsRunningAsAdministrator || button.Tag is not string tag ||
            !int.TryParse(tag, out slot) || slot is < 0 or > 2 ||
            App.CurrentWindow is not MainWindow currentWindow)
        {
            return false;
        }

        mainWindow = currentWindow;
        return true;
    }

    private bool TryGetPlacementWindow(FrameworkElement target, int slot, int? pid, out nint window)
    {
        window = 0;
        if (pid is int processId && GameWindow.TryGetTopLevelWindow(processId, out window))
            return true;

        ShowGameWindowPlacementResult(target, ClientTitle(slot), "게임 창을 찾을 수 없습니다. 해당 클라이언트 창을 화면에 표시해 주세요.", Symbol.Important);
        return false;
    }

    private bool TrySaveGameWindowPlacement(FrameworkElement target, GameWindowPlacementSettings settings, string title)
    {
        try
        {
            AppDataManager.GameWindowPlacementPreferences = settings;
            _gameWindowPlacementSettings = settings;
            return true;
        }
        catch (Exception ex)
        {
            App.ExceptionHandler.RecordRecoverable(ex, "GameExtensionSettingPage.SaveGameWindowPlacement");
            ShowGameWindowPlacementResult(target, title, "창 위치 설정을 저장하지 못했습니다.", Symbol.Cancel);
            return false;
        }
    }

    private void ReportGameWindowPlacementError(FrameworkElement target, int slot, int? pid, int errorCode, string operation, string message)
    {
        App.ExceptionHandler.RecordRecoverable(new Win32Exception(errorCode),
            $"GameExtensionSettingPage.{operation} (slot {slot + 1}, PID {pid})");
        ShowGameWindowPlacementResult(target, ClientTitle(slot), $"{message} (Windows 오류 {errorCode})", Symbol.Cancel);
    }

    private void ShowGameWindowPlacementResult(FrameworkElement target, string title, string message, Symbol icon)
    {
        _pendingGameWindowPlacementTip = new(target, title, message, icon);
        if (TeachingTip_GameWindowPlacement.IsOpen)
        {
            _closingGameWindowPlacementTip = true;
            TeachingTip_GameWindowPlacement.IsOpen = false;
        }
        else
        {
            OpenPendingGameWindowPlacementTip();
        }
    }

    private void OpenPendingGameWindowPlacementTip()
    {
        if (_closingGameWindowPlacementTip || _pendingGameWindowPlacementTip is not { } pending)
            return;

        _pendingGameWindowPlacementTip = null;
        if (!IsLoaded || !pending.Target.IsLoaded)
            return;

        TeachingTip_GameWindowPlacement.Target = pending.Target;
        TeachingTip_GameWindowPlacement.Title = pending.Title;
        TeachingTip_GameWindowPlacement.Subtitle = pending.Message;
        TeachingTip_GameWindowPlacement.IconSource = new SymbolIconSource { Symbol = pending.Icon };
        TeachingTip_GameWindowPlacement.IsOpen = true;
    }

    private void DismissGameWindowPlacementTip()
    {
        _pendingGameWindowPlacementTip = null;
        TeachingTip_GameWindowPlacement.IsOpen = false;
    }

    private void GameWindowPlacementTip_Closing(TeachingTip sender, TeachingTipClosingEventArgs args)
        => _closingGameWindowPlacementTip = true;

    private void GameWindowPlacementTip_Closed(TeachingTip sender, TeachingTipClosedEventArgs args)
    {
        _closingGameWindowPlacementTip = false;
        if (_pendingGameWindowPlacementTip is not null)
        {
            DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, () => _ = SafeExecution.RunHandledAsync(
                OpenPendingGameWindowPlacementTip, "GameExtensionSettingPage.ReopenGameWindowPlacementTip"));
        }
    }

    private sealed record GameWindowPlacementTip(FrameworkElement Target, string Title, string Message, Symbol Icon);

    private static string FormatPosition(WindowPosition position) => $"({position.X}, {position.Y})";

    private static string ClientTitle(int slot) => $"{slot + 1}번 클라이언트";
}
