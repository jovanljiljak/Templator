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
    readonly ToolStripMenuItem _pauseItem, _startupItem;
    MainForm? _main;
    PickerForm? _picker;
    HashSet<HotkeyCombo> _failed = new();
    bool _paused, _toldAboutTray;

    public TrayApp(bool startHidden)
    {
        var loadError = _store.Load();

        _pauseItem = new ToolStripMenuItem("Pause hotkeys", null, (_, _) => { _paused = !_paused; ApplyHotkeys(); });
        _startupItem = new ToolStripMenuItem("Start with Windows", null, (_, _) =>
        {
            Startup.SetEnabled(!Startup.IsEnabled);
            _main?.SyncStartupCheckbox();
        });
        var menu = new ContextMenuStrip();
        menu.Items.Add(new ToolStripMenuItem("Open Templator", null, (_, _) => ShowMain()) { Font = new Font(menu.Font, FontStyle.Bold) });
        menu.Items.Add(_pauseItem);
        menu.Items.Add(_startupItem);
        menu.Items.Add("Open templates folder", null, (_, _) => OpenDataFolder());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Exit", null, (_, _) => Exit());
        menu.Opening += (_, _) =>
        {
            _pauseItem.Checked = _paused;
            _startupItem.Checked = Startup.IsEnabled;
        };

        _tray = new NotifyIcon { Icon = _icon, Text = "Templator", ContextMenuStrip = menu, Visible = true };
        _tray.MouseClick += (_, e) => { if (e.Button == MouseButtons.Left) ShowMain(); };

        _hotkeys.Pressed += OnHotkey;
        _hotkeys.ShowRequested += ShowMain;
        ApplyHotkeys();

        if (loadError != null)
            MessageBox.Show(loadError, "Templator", MessageBoxButtons.OK, MessageBoxIcon.Warning);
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
        picker.FormClosed += (_, _) =>
        {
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
            _main = new MainForm(_store, _icon, ApplyHotkeys);
            _main.SetHotkeyStatus(_failed, _paused);
            _main.FormClosing += (_, e) =>
            {
                if (e.CloseReason != CloseReason.UserClosing) return;
                e.Cancel = true; // closing the window keeps Templator running in the tray
                _main.Hide();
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

/// <summary>Draws the tray and window icon at run time.</summary>
internal static class AppIcon
{
    public static Icon Create()
    {
        using var bmp = new Bitmap(32, 32);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            using var path = new GraphicsPath();
            const int r = 8;
            path.AddArc(1, 1, r * 2, r * 2, 180, 90);
            path.AddArc(31 - r * 2, 1, r * 2, r * 2, 270, 90);
            path.AddArc(31 - r * 2, 31 - r * 2, r * 2, r * 2, 0, 90);
            path.AddArc(1, 31 - r * 2, r * 2, r * 2, 90, 90);
            path.CloseFigure();
            using var fill = new SolidBrush(Color.FromArgb(37, 99, 235));
            g.FillPath(fill, path);
            using var font = new Font("Segoe UI", 18, FontStyle.Bold, GraphicsUnit.Pixel);
            TextRenderer.DrawText(g, "T", font, new Rectangle(0, 0, 32, 32), Color.White,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }
        return Icon.FromHandle(bmp.GetHicon());
    }
}
