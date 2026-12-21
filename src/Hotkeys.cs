namespace Templator;

/// <summary>A hidden window that owns the global hotkeys and receives their key presses.</summary>
internal sealed class HotkeyManager : NativeWindow, IDisposable
{
    readonly Dictionary<int, HotkeyCombo> _registered = new();

    public event Action<HotkeyCombo>? Pressed;
    /// <summary>Raised when a second copy of Templator was started.</summary>
    public event Action? ShowRequested;

    public HotkeyManager() => CreateHandle(new CreateParams { Caption = "Templator hotkey window" });

    /// <summary>Registers each distinct combo once. Returns the combos Windows refused (already taken).</summary>
    public HashSet<HotkeyCombo> RegisterAll(IEnumerable<HotkeyCombo> combos)
    {
        UnregisterAll();
        var failed = new HashSet<HotkeyCombo>();
        int id = 1;
        foreach (var combo in combos.Distinct())
        {
            if (Native.RegisterHotKey(Handle, id, (uint)combo.Modifiers | Native.MOD_NOREPEAT, (uint)combo.Key))
                _registered[id++] = combo;
            else
                failed.Add(combo);
        }
        return failed;
    }

    public void UnregisterAll()
    {
        foreach (var id in _registered.Keys) Native.UnregisterHotKey(Handle, id);
        _registered.Clear();
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == Native.WM_HOTKEY && _registered.TryGetValue((int)m.WParam, out var combo))
        {
            Pressed?.Invoke(combo);
            return;
        }
        if (m.Msg == Native.WM_SHOWME)
        {
            ShowRequested?.Invoke();
            return;
        }
        base.WndProc(ref m);
    }

    public void Dispose()
    {
        UnregisterAll();
        DestroyHandle();
    }
}
