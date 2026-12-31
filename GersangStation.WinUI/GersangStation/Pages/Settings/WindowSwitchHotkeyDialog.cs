using GersangStation.Diagnostics;
using GersangStation.Shared.GameWindows.Switching;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using System;
using WindowSwitchService = GersangStation.Services.WindowSwitchService;

namespace GersangStation.Main.Setting;

internal sealed class WindowSwitchHotkeyDialog : AppContentDialog
{
    private readonly WindowSwitchService _switchService;
    private readonly Func<WindowSwitchHotkey, string?> _save;
    private readonly DispatcherQueueTimer _timer;
    private readonly TextBlock _pressed = new() { Text = "없음", TextWrapping = TextWrapping.Wrap };
    private readonly TextBlock _candidateText = new() { Text = "없음", TextWrapping = TextWrapping.Wrap };
    private readonly InfoBar _error = new() { Severity = InfoBarSeverity.Error, IsClosable = false };
    private bool _capturing;
    private readonly WindowSwitchHotkeyCapture _capture = new();

    internal WindowSwitchHotkeyDialog(
        XamlRoot xamlRoot,
        WindowSwitchService switchService,
        string title,
        Func<WindowSwitchHotkey, string?> save)
    {
        _switchService = switchService;
        _save = save;
        XamlRoot = xamlRoot;
        Title = title;
        PrimaryButtonText = "저장";
        PrimaryButtonStyle = (Style)Application.Current.Resources["AccentButtonStyle"];
        CloseButtonText = "취소";
        DefaultButton = ContentDialogButton.None;
        IsPrimaryButtonEnabled = false;

        StackPanel content = new() { Spacing = 12 };
        content.Children.Add(new TextBlock
        {
            Text = "Ctrl, Alt, Shift 중 하나 이상과 다른 키 하나를 함께 누르세요.",
            TextWrapping = TextWrapping.Wrap
        });
        content.Children.Add(CreateShortcutReadout("입력 중인 키", _pressed));
        content.Children.Add(CreateShortcutReadout("저장할 단축키", _candidateText));
        content.Children.Add(_error);
        Content = content;

        _timer = DispatcherQueue.CreateTimer();
        _timer.Interval = TimeSpan.FromMilliseconds(16);
        _timer.Tick += (_, _) => ReadKeys();
        Opened += (_, _) =>
        {
            _switchService.SetCaptureActive(true);
            _capturing = true;
            _timer.Start();
        };
        Closed += (_, _) => StopCapture();
        PrimaryButtonClick += SaveHotkey;
        PreviewKeyDown += ObserveKeyEvent;
        PreviewKeyUp += ObserveKeyEvent;
    }

    private static StackPanel CreateShortcutReadout(string heading, TextBlock shortcut)
    {
        StackPanel readout = new() { Spacing = 4 };
        readout.Children.Add(new TextBlock { Text = heading, FontWeight = FontWeights.SemiBold });
        readout.Children.Add(shortcut);
        return readout;
    }

    internal void StopCapture()
    {
        if (!_capturing)
            return;

        _capturing = false;
        _timer.Stop();
        _switchService.SetCaptureActive(false);
    }

    private void ObserveKeyEvent(object sender, KeyRoutedEventArgs e)
    {
        if (_capturing && WindowSwitchHotkey.IsSupportedKey((int)e.Key))
        {
            e.Handled = true;
            ReadKeys();
        }
    }

    private void ReadKeys()
    {
        if (!_capture.Read(_switchService.IsCaptureForeground))
            return;

        _pressed.Text = _capture.Pressed;
        if (!_capture.HasNewCombination)
            return;

        _candidateText.Text = _capture.Candidate?.ToString() ?? "없음";
        IsPrimaryButtonEnabled = _capture.Candidate.HasValue;
        ShowError(_capture.Error);
    }

    private void SaveHotkey(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        if (_capture.Candidate is not { } hotkey)
        {
            args.Cancel = true;
            return;
        }

        string? error = _save(hotkey);
        args.Cancel = error is not null;
        ShowError(error);
    }

    private void ShowError(string? error)
    {
        _error.Message = error ?? string.Empty;
        _error.IsOpen = error is not null;
    }
}
