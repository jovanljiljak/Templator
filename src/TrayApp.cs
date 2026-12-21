using System.Diagnostics;
using System.Drawing.Drawing2D;
using Microsoft.Win32;

namespace Templator;

/// <summary>Runs Templator from the notification area: owns the tray icon, hotkeys and windows.</summary>
internal sealed class TrayApp : ApplicationContext
{
    readonly TemplateStore _store = new(TemplateStore.DefaultPath);
    readonly HotkeyManager _hotkeys = new();
    readonly NotifyIcon _tray;
    readonly Icon _icon = AppIcon.Create();
    readonly ToolStripMenuItem _pauseItem, _startupItem, _darkItem;
    MainForm? _main;
    PickerForm? _picker;
    HashSet<HotkeyCombo> _failed = new();
    bool _paused, _toldAboutTray;

    public TrayApp(bool startHidden)
    {
        var loadError = _store.Load();
        Theme.Apply(_store.DarkTheme);

        _pauseItem = new ToolStripMenuItem("Pause hotkeys", null, (_, _) => { _paused = !_paused; ApplyHotkeys(); });
        _darkItem = new ToolStripMenuItem("Dark theme", null, (_, _) => ToggleTheme());
        _startupItem = new ToolStripMenuItem("Start with Windows", null, (_, _) =>
        {
            Startup.SetEnabled(!Startup.IsEnabled);
            _main?.SyncStartupCheckbox();
        });
        var menu = new ContextMenuStrip();
        WarmMenuRenderer.Style(menu);
        menu.Items.Add(new ToolStripMenuItem("Open Templator", null, (_, _) => ShowMain()) { Font = new Font(menu.Font, FontStyle.Bold) });
        menu.Items.Add(_pauseItem);
        menu.Items.Add(_startupItem);
        menu.Items.Add(_darkItem);
        menu.Items.Add("Open templates folder", null, (_, _) => OpenDataFolder());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Exit", null, (_, _) => Exit());
        menu.Opening += (_, _) =>
        {
            _pauseItem.Checked = _paused;
            _startupItem.Checked = Startup.IsEnabled;
            _darkItem.Checked = Theme.IsDark;
        };

        _tray = new NotifyIcon { Icon = _icon, Text = "Templator", ContextMenuStrip = menu, Visible = true };
        _tray.MouseClick += (_, e) => { if (e.Button == MouseButtons.Left) ShowMain(); };

        _hotkeys.Pressed += OnHotkey;
        _hotkeys.ShowRequested += ShowMain;
        ApplyHotkeys();

        if (loadError != null)
            ThemedDialog.Notice(null, "Templates file problem", loadError);
        if (!startHidden) ShowMain();
    }

    void ApplyHotkeys()
    {
        if (_paused)
        {
            _hotkeys.UnregisterAll();
            _failed = new();
        }
        else
        {
            _failed = _hotkeys.RegisterAll(_store.Templates.Select(t => t.Combo));
        }
        _tray.Text = _paused ? "Templator (paused)" : "Templator";
        _main?.SetHotkeyStatus(_failed, _paused);
    }

    void OnHotkey(HotkeyCombo combo)
    {
        var target = Native.GetForegroundWindow();
        var matches = _store.Templates.Where(t => t.Combo == combo).ToList();
        if (matches.Count == 0) return;
        if (matches.Count == 1)
        {
            _ = Paster.PasteAsync(target, matches[0].Text);
            return;
        }

        _picker?.Close();
        var anchor = Native.GetCaretScreenPosition(target) ?? Cursor.Position;
        var picker = new PickerForm(matches, combo, anchor);
        _picker = picker;
        bool handled = false;
        picker.FormClosed += (_, _) =>
        {
            // Closing can raise this more than once (e.g. the pop-up also loses focus as it closes),
            // so paste only the first time.
            if (handled) return;
            handled = true;
            if (_picker == picker) _picker = null;
            if (picker.Chosen is { } chosen) _ = Paster.PasteAsync(target, chosen.Text);
        };
        picker.Show();
        Native.SetForegroundWindow(picker.Handle);
        picker.Activate();
    }

    void ShowMain()
    {
        if (_main == null || _main.IsDisposed)
        {
            _main = new MainForm(_store, _icon, ApplyHotkeys, ToggleTheme);
            _main.SetHotkeyStatus(_failed, _paused);
            _main.FormClosing += (sender, e) =>
            {
                if (e.CloseReason != CloseReason.UserClosing) return;
                e.Cancel = true; // closing the window keeps Templator running in the tray
                ((Form)sender!).Hide();
                if (!_toldAboutTray)
                {
                    _toldAboutTray = true;
                    _tray.ShowBalloonTip(3000, "Templator is still running",
                        "Your hotkeys keep working. Click the tray icon to open Templator, or right-click it to exit.",
                        ToolTipIcon.Info);
                }
            };
        }
        _main.Show();
        if (_main.WindowState == FormWindowState.Minimized) _main.WindowState = FormWindowState.Normal;
        _main.Activate();
    }

    /// <summary>Switches light/dark, saves the choice, and reopens the window in the new colors.</summary>
    void ToggleTheme()
    {
        _store.DarkTheme = !Theme.IsDark;
        Theme.Apply(_store.DarkTheme);
        try { _store.Save(); } catch { /* the theme still applies for this session */ }

        if (_main != null && !_main.IsDisposed)
        {
            bool wasVisible = _main.Visible;
            var bounds = _main.Bounds;
            var editor = _main.SaveEditorState(); // keep an open New/Edit tab and what was typed
            var old = _main;
            _main = null;
            old.Dispose();
            if (wasVisible)
            {
                ShowMain();
                _main!.Bounds = bounds;
                if (editor != null) _main.RestoreEditorState(editor);
            }
        }
    }

    void OpenDataFolder()
    {
        var dir = Path.GetDirectoryName(_store.FilePath)!;
        Directory.CreateDirectory(dir);
        Process.Start(new ProcessStartInfo("explorer.exe", $"\"{dir}\"") { UseShellExecute = true });
    }

    void Exit()
    {
        _picker?.Close();
        _hotkeys.Dispose();
        _tray.Visible = false;
        _tray.Dispose();
        _main?.Dispose();
        ExitThread();
    }
}

/// <summary>Turns "start with Windows" on or off for the current user.</summary>
internal static class Startup
{
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    const string ValueName = "Templator";

    static string Command => $"\"{Environment.ProcessPath}\" --tray";

    public static bool IsEnabled
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey);
            return key?.GetValue(ValueName) is string value && value == Command;
        }
    }

    public static void SetEnabled(bool enabled)
    {
        using var key = Registry.CurrentUser.CreateSubKey(RunKey);
        if (enabled) key.SetValue(ValueName, Command);
        else key.DeleteValue(ValueName, throwOnMissingValue: false);
    }
}

/// <summary>Draws the tray and window icon at run time: a green rounded square with a white T.</summary>
internal static class AppIcon
{
    public static Bitmap CreateBitmap(int size)
    {
        var bmp = new Bitmap(size, size);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        Theme.FillRound(g, Theme.Accent, new RectangleF(0.5f, 0.5f, size - 1.5f, size - 1.5f), size * 0.26f);
        using var font = new Font("Georgia", size * 0.6f, FontStyle.Bold, GraphicsUnit.Pixel);
        using var white = new SolidBrush(Color.White);
        using var center = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        g.DrawString("T", font, white, new RectangleF(0, size * 0.03f, size, size), center);
        return bmp;
    }

    public static Icon Create()
    {
        using var bmp = CreateBitmap(32);
        return Icon.FromHandle(bmp.GetHicon());
    }
}
