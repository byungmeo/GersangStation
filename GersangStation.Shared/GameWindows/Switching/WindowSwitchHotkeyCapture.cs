using System.Runtime.InteropServices;

namespace GersangStation.Shared.GameWindows.Switching;

/// <summary>Tracks a shortcut only while its editor has focus. Poll on the UI thread and on key events.</summary>
public sealed class WindowSwitchHotkeyCapture
{
    private static readonly int[] CaptureKeys = Enumerable.Range(0, 256)
        .Where(WindowSwitchHotkey.IsSupportedKey).ToArray();
    private readonly List<int> _pressedKeys = [];
    private WindowSwitchModifiers _lastModifiers;
    private bool _ready;

    public WindowSwitchHotkey? Candidate { get; private set; }
    public string Pressed { get; private set; } = "없음";
    public string? Error { get; private set; }

    public bool HasNewCombination { get; private set; }

    public bool Read(nint editorWindow) => Read(editorWindow == GameWindowSwitchNative.GetForegroundWindow());

    public bool Read(bool foreground)
    {
        if (!foreground)
            return Update(false, WindowSwitchModifiers.None, []);

        WindowSwitchModifiers modifiers = WindowSwitchHotkey.ReadModifiers();
        Span<int> keys = stackalloc int[CaptureKeys.Length];
        int count = 0;
        foreach (int key in CaptureKeys)
            if (WindowSwitchHotkey.IsKeyDown(key))
                keys[count++] = key;
        return Update(true, modifiers, keys[..count]);
    }

    /// <summary>Returns true when the displayed input changed. Supply supported keys in virtual-key order.</summary>
    public bool Update(bool foreground, WindowSwitchModifiers modifiers, ReadOnlySpan<int> keys)
    {
        HasNewCombination = false;
        if (!foreground)
        {
            _ready = false;
            bool changed = _lastModifiers != WindowSwitchModifiers.None || _pressedKeys.Count != 0;
            _lastModifiers = WindowSwitchModifiers.None;
            _pressedKeys.Clear();
            Pressed = "없음";
            return changed;
        }

        if (!_ready)
        {
            _ready = modifiers == WindowSwitchModifiers.None && keys.IsEmpty;
            return false;
        }
        if (modifiers == _lastModifiers && keys.SequenceEqual(CollectionsMarshal.AsSpan(_pressedKeys)))
            return false;

        // Preserve the combination if modifiers are released before the main key.
        bool releasingModifiers = modifiers == WindowSwitchModifiers.None && keys.Length == 1 &&
            Candidate is { } previous && previous.Key == keys[0] &&
            _pressedKeys.Count == 1 && _pressedKeys[0] == keys[0];
        _lastModifiers = modifiers;
        _pressedKeys.Clear();
        foreach (int key in keys)
            _pressedKeys.Add(key);
        Pressed = modifiers != WindowSwitchModifiers.None || !keys.IsEmpty
            ? WindowSwitchHotkey.FormatKeys(modifiers, _pressedKeys)
            : "없음";

        if (keys.IsEmpty || releasingModifiers)
            return true;

        HasNewCombination = true;
        WindowSwitchHotkey hotkey = new(modifiers, keys[0]);
        if (keys.Length != 1 || !hotkey.IsValid)
        {
            Candidate = null;
            Error = keys.Length > 1 ? "Ctrl, Alt, Shift를 제외한 키는 하나만 누르세요." : "사용할 수 없는 키 조합입니다.";
            return true;
        }

        Candidate = hotkey;
        Error = null;
        return true;
    }
}
