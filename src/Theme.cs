using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace Templator;

/// <summary>Warm, soft palette with rounded shapes, and the drawing helpers every window uses.</summary>
internal static class Theme
{
    public static bool IsDark { get; private set; }

    public static Color Accent { get; private set; }
    public static Color AccentDark { get; private set; }      // primary button hover
    public static Color AccentLight { get; private set; }     // selected rows, menu hover
    public static Color AccentDisabled { get; private set; }
    public static Color Background { get; private set; }
    public static Color Surface { get; private set; }
    public static Color Sunken { get; private set; }          // tab bar, chips, badges
    public static Color Border { get; private set; }
    public static Color FieldBorder { get; private set; }
    public static Color Hover { get; private set; }
    public static Color Text { get; private set; }
    public static Color Muted { get; private set; }
    public static Color Danger { get; private set; }

    static Theme() => Apply(dark: false);

    /// <summary>Switches the palette. Windows opened afterwards use the new colors.</summary>
    public static void Apply(bool dark)
    {
        IsDark = dark;
        if (dark)
        {
            // Claude's warm dark greys with the green accent.
            Accent = Color.FromArgb(60, 155, 102);
            AccentDark = Color.FromArgb(74, 172, 116);
            AccentLight = Color.FromArgb(42, 69, 53);
            AccentDisabled = Color.FromArgb(52, 82, 64);
            Background = Color.FromArgb(38, 38, 36);
            Surface = Color.FromArgb(48, 48, 46);
            Sunken = Color.FromArgb(31, 30, 29);
            Border = Color.FromArgb(62, 62, 56);
            FieldBorder = Color.FromArgb(88, 87, 81);
            Hover = Color.FromArgb(58, 58, 55);
            Text = Color.FromArgb(250, 249, 245);
            Muted = Color.FromArgb(166, 163, 154);
            Danger = Color.FromArgb(229, 105, 94);
        }
        else
        {
            Accent = Color.FromArgb(46, 139, 87);
            AccentDark = Color.FromArgb(36, 112, 70);
            AccentLight = Color.FromArgb(230, 242, 234);
            AccentDisabled = Color.FromArgb(160, 195, 175);
            Background = Color.FromArgb(250, 249, 245);
            Surface = Color.White;
            Sunken = Color.FromArgb(240, 238, 230);
            Border = Color.FromArgb(229, 226, 217);
            FieldBorder = Color.FromArgb(207, 203, 192);
            Hover = Color.FromArgb(244, 242, 236);
            Text = Color.FromArgb(31, 30, 29);
            Muted = Color.FromArgb(115, 114, 108);
            Danger = Color.FromArgb(185, 56, 46);
        }
    }

    [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
    static extern int SetWindowTheme(IntPtr hwnd, string? appName, string? idList);

    /// <summary>Gives a control dark scroll bars in dark mode (Windows 10 1809 and later).</summary>
    public static void ApplyScrollbars(Control c)
    {
        void Set() { if (IsDark) SetWindowTheme(c.Handle, "DarkMode_Explorer", null); }
        if (c.IsHandleCreated) Set(); else c.HandleCreated += (_, _) => Set();
    }

    public static Font Ui(float size, FontStyle style = FontStyle.Regular) => new("Segoe UI", size, style);
    public static Font UiSemibold(float size) => new("Segoe UI Semibold", size);
    public static Font Heading(float size) => new("Georgia", size);

    public static GraphicsPath Round(RectangleF r, float radius)
    {
        var path = new GraphicsPath();
        float d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
        if (d <= 0) { path.AddRectangle(r); return path; }
        path.AddArc(r.X, r.Y, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    public static void FillRound(Graphics g, Color color, RectangleF r, float radius)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var path = Round(r, radius);
        using var brush = new SolidBrush(color);
        g.FillPath(brush, path);
    }

    public static void DrawRound(Graphics g, Color color, RectangleF r, float radius, float width = 1f)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var path = Round(r, radius);
        using var pen = new Pen(color, width);
        g.DrawPath(pen, path);
    }

    static bool IsWindows11 => Environment.OSVersion.Version.Build >= 22000;

    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

    /// <summary>
    /// Rounds a borderless window's corners: smooth system rounding on Windows 11,
    /// a rounded window shape on Windows 10.
    /// </summary>
    public static void RoundWindow(Form form, int radius)
    {
        void Apply()
        {
            if (IsWindows11)
            {
                int round = 2; // DWMWCP_ROUND
                DwmSetWindowAttribute(form.Handle, 33, ref round, sizeof(int));
                return;
            }
            if (form.WindowState == FormWindowState.Maximized) { form.Region = null; return; }
            using var path = Round(new RectangleF(0, 0, form.Width + 1, form.Height + 1), radius);
            form.Region = new Region(path);
        }
        form.HandleCreated += (_, _) => Apply();
        form.Resize += (_, _) => { if (!IsWindows11) Apply(); };
    }

    /// <summary>Drop shadow class style. Only on Windows 11, where it follows the rounded corners.</summary>
    public static int ShadowClassStyle => IsWindows11 ? 0x00020000 : 0;
}

/// <summary>A rounded panel: white card, tinted tab bar, and so on. Children sit inside its padding.</summary>
internal class Card : Panel
{
    public int Radius { get; set; } = 14;
    public Color Fill { get; set; } = Theme.Surface;
    public Color? Outline { get; set; } = Theme.Border;

    public Card()
    {
        DoubleBuffered = true;
        SetStyle(ControlStyles.ResizeRedraw | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        Padding = new Padding(12);
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        e.Graphics.Clear(Parent?.BackColor ?? Theme.Background);
        var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        Theme.FillRound(e.Graphics, Fill, r, Radius);
        if (Outline is { } o) Theme.DrawRound(e.Graphics, o, r, Radius);
    }

    // Children use the card's fill as their background.
    public override Color BackColor { get => Fill; set { } }
}

/// <summary>A rounded button. Primary is filled green, Secondary is outlined, Ghost has no outline.</summary>
internal sealed class RoundButton : Button
{
    public enum Kind { Primary, Secondary, Danger, DangerSolid, Ghost }

    readonly Kind _kind;
    bool _hover, _down;
    public int Radius { get; set; } = 10;

    public RoundButton(string text, Kind kind = Kind.Secondary)
    {
        _kind = kind;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.SupportsTransparentBackColor, true);
        Cursor = Cursors.Hand;
        Font = kind is Kind.Primary or Kind.DangerSolid ? Theme.UiSemibold(10f) : Theme.Ui(10f);
        Text = text;
        FitToText();
    }

    public void FitToText(int minWidth = 0)
    {
        var size = TextRenderer.MeasureText(Text, Font);
        Size = new Size(Math.Max(minWidth, size.Width + 32), 36);
    }

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = _down = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { _down = true; Invalidate(); base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { _down = false; Invalidate(); base.OnMouseUp(e); }
    protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
    protected override bool ShowFocusCues => false;

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Parent?.BackColor ?? Theme.Background);
        var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);

        Color fill, text, outline = Color.Empty;
        switch (_kind)
        {
            case Kind.Primary:
                fill = !Enabled ? Theme.AccentDisabled : _down || _hover ? Theme.AccentDark : Theme.Accent;
                text = Color.White;
                break;
            case Kind.DangerSolid:
                fill = _down || _hover ? Color.FromArgb(150, 42, 34) : Theme.Danger;
                text = Color.White;
                break;
            case Kind.Ghost:
                fill = _down ? Theme.Sunken : _hover ? Theme.Hover : Parent?.BackColor ?? Theme.Background;
                text = Enabled ? Theme.Text : Theme.FieldBorder;
                break;
            default:
                fill = _down ? Theme.Sunken : _hover && Enabled ? Theme.Hover : Theme.Surface;
                outline = Theme.Border;
                text = !Enabled ? Theme.FieldBorder : _kind == Kind.Danger ? Theme.Danger : Theme.Text;
                break;
        }
        Theme.FillRound(g, fill, r, Radius);
        if (outline != Color.Empty) Theme.DrawRound(g, outline, r, Radius);
        if (Focused && _kind != Kind.Ghost)
            Theme.DrawRound(g, Color.FromArgb(120, Theme.Accent), RectangleF.Inflate(r, -1.5f, -1.5f), Radius - 1, 1.5f);
        TextRenderer.DrawText(g, Text, Font, Rectangle.Round(r), text,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
    }
}

/// <summary>
/// A rounded input frame around a borderless TextBox or a ComboBox.
/// The outline turns green while the input has focus; Shadow adds a soft drop shadow.
/// </summary>
internal sealed class Field : Panel
{
    const int ShadowSize = 3;
    readonly bool _shadow;
    bool _focused;

    public Field(Control inner, bool shadow = false)
    {
        _shadow = shadow;
        DoubleBuffered = true;
        SetStyle(ControlStyles.ResizeRedraw | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        int extra = shadow ? ShadowSize : 0;
        Padding = new Padding(10, 7, 10 + extra, 7 + extra);
        inner.Dock = DockStyle.Fill;
        inner.BackColor = Theme.Surface;
        inner.ForeColor = Theme.Text;
        inner.GotFocus += (_, _) => { _focused = true; Invalidate(); };
        inner.LostFocus += (_, _) => { _focused = false; Invalidate(); };
        Click += (_, _) => inner.Focus();
        Controls.Add(inner);
        Height = inner.Height + Padding.Vertical;
    }

    public override Color BackColor { get => Theme.Surface; set { } }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Parent?.BackColor ?? Theme.Surface);
        int extra = _shadow ? ShadowSize : 0;
        var r = new RectangleF(0.5f, 0.5f, Width - 1.5f - extra, Height - 1.5f - extra);
        if (_shadow)
            for (int i = ShadowSize; i >= 1; i--)
                Theme.FillRound(g, Color.FromArgb(Theme.IsDark ? 40 : 14, 0, 0, 0), new RectangleF(r.X + i, r.Y + i, r.Width, r.Height), 10);
        Theme.FillRound(g, Theme.Surface, r, 10);
        if (_focused) Theme.DrawRound(g, Theme.Accent, RectangleF.Inflate(r, -0.5f, -0.5f), 10, 2f);
        else Theme.DrawRound(g, Theme.FieldBorder, r, 10);
    }
}

/// <summary>Rounded "pill" tabs in a tinted bar, like a segmented control.</summary>
internal sealed class PillTabs : Control
{
    readonly List<string> _items = new();
    int _selected, _hover = -1;

    public event Action<int>? TabClicked;

    public PillTabs()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw, true);
        Font = Theme.Ui(10f);
        Height = 42;
        Cursor = Cursors.Hand;
    }

    public void SetTabs(params string[] items)
    {
        _items.Clear();
        _items.AddRange(items);
        _selected = Math.Min(_selected, _items.Count - 1);
        Width = Rects().LastOrDefault().Right + 4;
        Invalidate();
    }

    public int SelectedIndex
    {
        get => _selected;
        set { _selected = value; Invalidate(); }
    }

    List<Rectangle> Rects()
    {
        var list = new List<Rectangle>();
        int x = 4;
        using var bold = Theme.UiSemibold(10f);
        foreach (var item in _items)
        {
            int w = TextRenderer.MeasureText(item, bold).Width + 32;
            list.Add(new Rectangle(x, 4, w, Height - 8));
            x += w + 2;
        }
        return list;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        int h = Rects().FindIndex(r => r.Contains(e.Location));
        if (h != _hover) { _hover = h; Invalidate(); }
    }

    protected override void OnMouseLeave(EventArgs e) { _hover = -1; Invalidate(); }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        int i = Rects().FindIndex(r => r.Contains(e.Location));
        if (i >= 0) TabClicked?.Invoke(i);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Parent?.BackColor ?? Theme.Background);
        Theme.FillRound(g, Theme.Sunken, new RectangleF(0, 0, Width - 1, Height - 1), 12);
        var rects = Rects();
        using var bold = Theme.UiSemibold(10f);
        for (int i = 0; i < rects.Count; i++)
        {
            var r = rects[i];
            bool sel = i == _selected;
            if (sel)
            {
                Theme.FillRound(g, Color.FromArgb(14, 0, 0, 0), new RectangleF(r.X, r.Y + 1, r.Width, r.Height), 9);
                Theme.FillRound(g, Theme.Surface, r, 9);
            }
            else if (i == _hover)
                Theme.FillRound(g, Theme.Hover, r, 9);
            TextRenderer.DrawText(g, _items[i], sel ? bold : Font, r, sel ? Theme.Text : Theme.Muted,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
    }
}

/// <summary>A check box with a rounded green box and white tick.</summary>
internal sealed class ThemedCheckBox : CheckBox
{
    public ThemedCheckBox()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        AutoSize = false;
        Cursor = Cursors.Hand;
        ForeColor = Theme.Text;
    }

    protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); FitSize(); }
    protected override void OnFontChanged(EventArgs e) { base.OnFontChanged(e); FitSize(); }
    protected override void OnCheckedChanged(EventArgs e) { base.OnCheckedChanged(e); Invalidate(); }

    void FitSize()
    {
        var text = TextRenderer.MeasureText(Text, Font);
        Size = new Size(18 + 8 + text.Width, Math.Max(22, text.Height + 2));
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Parent?.BackColor ?? Theme.Surface);
        var box = new RectangleF(0.5f, (Height - 18) / 2f, 17, 17);
        if (Checked)
        {
            Theme.FillRound(g, Theme.Accent, box, 5);
            using var tick = new Pen(Color.White, 2f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
            g.DrawLines(tick, new[]
            {
                new PointF(box.X + 4, box.Y + 9), new PointF(box.X + 7.5f, box.Y + 12.5f), new PointF(box.X + 13, box.Y + 5),
            });
        }
        else
        {
            Theme.FillRound(g, Theme.Surface, box, 5);
            Theme.DrawRound(g, Focused ? Theme.Accent : Theme.FieldBorder, box, 5, Focused ? 1.5f : 1f);
        }
        var textRect = new Rectangle((int)box.Right + 8, 0, Width - (int)box.Right - 8, Height);
        TextRenderer.DrawText(g, Text, Font, textRect, Enabled ? ForeColor : Theme.Muted,
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPadding);
    }
}

/// <summary>Menu colors that match the warm theme (row menu and tray menu).</summary>
internal sealed class WarmMenuRenderer : ToolStripProfessionalRenderer
{
    public WarmMenuRenderer() : base(new Colors()) => RoundedEdges = true;

    /// <summary>Applies the theme to a menu: font, roomy rows and rounded corners.</summary>
    public static void Style(ContextMenuStrip menu)
    {
        menu.Renderer = new WarmMenuRenderer();
        menu.Font = Theme.Ui(10f);
        menu.ShowImageMargin = false;
        menu.Padding = new Padding(4, 6, 4, 6);
        menu.DropShadowEnabled = false; // the square system shadow would show behind the round corners
        // Row padding is set before the menu measures itself, and the rounded shape after it has
        // its final size. (Setting the padding after opening left the bottom rows cut off.)
        menu.Opening += (_, _) =>
        {
            foreach (ToolStripItem item in menu.Items)
                if (item is ToolStripMenuItem) item.Padding = new Padding(6, 5, 18, 5);
        };
        void Round()
        {
            using var path = Theme.Round(new RectangleF(0, 0, menu.Width + 1, menu.Height + 1), 10);
            menu.Region = new Region(path);
            menu.Invalidate();
        }
        menu.Opened += (_, _) => Round();
        menu.SizeChanged += (_, _) => { if (menu.Visible) Round(); };
    }

    protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
    {
        var s = e.ToolStrip;
        Theme.DrawRound(e.Graphics, Theme.FieldBorder, new RectangleF(0.5f, 0.5f, s.Width - 1.5f, s.Height - 1.5f), 10);
    }

    protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
    {
        e.Graphics.Clear(Theme.Surface);
    }

    protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
    {
        using var pen = new Pen(Theme.Border);
        int y = e.Item.Height / 2;
        e.Graphics.DrawLine(pen, 10, y, e.Item.Width - 10, y);
    }

    protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
    {
        if (!e.Item.Selected || !e.Item.Enabled) return;
        var r = new RectangleF(2, 1, e.Item.Width - 4, e.Item.Height - 2);
        Theme.FillRound(e.Graphics, Theme.AccentLight, r, 7);
    }

    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
    {
        bool shortcut = e.Item is ToolStripMenuItem mi && e.Text == mi.ShortcutKeyDisplayString;
        if (shortcut) e.TextColor = Theme.Muted;
        else if (e.Item.ForeColor != Theme.Danger) e.TextColor = e.Item.Enabled ? Theme.Text : Theme.Muted;
        base.OnRenderItemText(e);
    }

    sealed class Colors : ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground => Theme.Surface;
        public override Color MenuBorder => Theme.Border;
        public override Color MenuItemBorder => Color.Transparent;
        public override Color MenuItemSelected => Theme.AccentLight;
        public override Color ImageMarginGradientBegin => Theme.Surface;
        public override Color ImageMarginGradientMiddle => Theme.Surface;
        public override Color ImageMarginGradientEnd => Theme.Surface;
        public override Color SeparatorDark => Theme.Border;
        public override Color SeparatorLight => Theme.Surface;
    }
}
