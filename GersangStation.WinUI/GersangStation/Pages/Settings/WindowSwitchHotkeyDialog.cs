using GersangStation.Diagnostics;
using GersangStation.Shared.GameWindows.Switching;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using WindowSwitchService = GersangStation.Services.WindowSwitchService;

namespace GersangStation.Main.Setting;

internal sealed class WindowSwitchHotkeyDialog : AppContentDialog
{
    private static readonly int[] CaptureKeys = Enumerable.Range(0, 256)
        .Where(WindowSwitchHotkey.IsSupportedKey)
        .ToArray();

    private readonly WindowSwitchService _switchService;
    private readonly Func<WindowSwitchHotkey, string?> _save;
    private readonly DispatcherQueueTimer _timer;
    private readonly TextBlock _pressed = new() { Text = "없음", TextWrapping = TextWrapping.Wrap };
    private readonly TextBlock _candidateText = new() { Text = "없음", TextWrapping = TextWrapping.Wrap };
    private readonly InfoBar _error = new() { Severity = InfoBarSeverity.Error, IsClosable = false };
    private readonly List<int> _pressedKeys = [];
    private WindowSwitchHotkey? _candidate;
    private WindowSwitchModifiers _lastModifiers;
    private bool _capturing;
    private bool _ready;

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
        if (!_switchService.IsCaptureForeground)
        {
            _ready = false;
            _lastModifiers = WindowSwitchModifiers.None;
            _pressedKeys.Clear();
            _pressed.Text = "없음";
            return;
        }

        WindowSwitchModifiers modifiers = WindowSwitchHotkey.ReadModifiers();
        Span<int> keys = stackalloc int[CaptureKeys.Length];
        int count = 0;
        foreach (int key in CaptureKeys)
        {
            if (WindowSwitchHotkey.IsKeyDown(key))
                keys[count++] = key;
        }

        if (!_ready)
        {
            _ready = modifiers == WindowSwitchModifiers.None && count == 0;
            return;
        }

        if (modifiers == _lastModifiers && keys[..count].SequenceEqual(CollectionsMarshal.AsSpan(_pressedKeys)))
            return;

        bool releasingModifiers = modifiers == WindowSwitchModifiers.None && count == 1 &&
            _candidate is { } previous && previous.Key == keys[0] &&
            _pressedKeys.Count == 1 && _pressedKeys[0] == keys[0];
        _lastModifiers = modifiers;
        _pressedKeys.Clear();
        foreach (int key in keys[..count])
            _pressedKeys.Add(key);
        _pressed.Text = modifiers != WindowSwitchModifiers.None || count != 0
            ? WindowSwitchHotkey.FormatKeys(modifiers, _pressedKeys)
            : "없음";

        if (count == 0 || releasingModifiers)
        {
            // Releasing the modifiers before the main key keeps the captured combination.
            IsPrimaryButtonEnabled = _candidate.HasValue;
            return;
        }

        WindowSwitchHotkey hotkey = new(modifiers, keys[0]);
        if (count != 1 || !hotkey.IsValid)
        {
            _candidate = null;
            _candidateText.Text = "없음";
            IsPrimaryButtonEnabled = false;
            ShowError(count > 1 ? "Ctrl, Alt, Shift를 제외한 키는 하나만 누르세요." : "사용할 수 없는 키 조합입니다.");
            return;
        }

        _candidate = hotkey;
        _candidateText.Text = hotkey.ToString();
        IsPrimaryButtonEnabled = true;
        ShowError(null);
    }

    private void SaveHotkey(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        if (_candidate is not { } hotkey)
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
