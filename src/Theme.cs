namespace Templator;

/// <summary>Colors shared by every window.</summary>
internal static class Theme
{
    public static readonly Color Accent = Color.FromArgb(22, 163, 74);       // green
    public static readonly Color AccentDark = Color.FromArgb(21, 128, 61);
    public static readonly Color AccentLight = Color.FromArgb(232, 246, 237);
    public static readonly Color Surface = Color.White;
    public static readonly Color Background = Color.FromArgb(243, 245, 247);
    public static readonly Color Border = Color.FromArgb(214, 220, 226);
    public static readonly Color FieldBorder = Color.FromArgb(150, 160, 172);
    public static readonly Color Muted = Color.FromArgb(100, 110, 120);
    public static readonly Color Danger = Color.FromArgb(200, 40, 40);
}

/// <summary>
/// A white box with a visible border and a soft drop shadow around one control.
/// The border turns green while the control has focus.
/// </summary>
internal sealed class ShadowBox : Panel
{
    const int Shadow = 4;
    bool _focused;

    public ShadowBox(Control inner, int width)
    {
        DoubleBuffered = true;
        SetStyle(ControlStyles.ResizeRedraw, true);
        BackColor = Theme.Surface;
        Padding = new Padding(3, 3, 3 + Shadow, 3 + Shadow);
        inner.Dock = DockStyle.Fill;
        inner.GotFocus += (_, _) => { _focused = true; Invalidate(); };
        inner.LostFocus += (_, _) => { _focused = false; Invalidate(); };
        Controls.Add(inner);
        Size = new Size(width, inner.Height + 6 + Shadow);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        var box = new Rectangle(0, 0, Width - Shadow - 1, Height - Shadow - 1);
        using (var shadow = new SolidBrush(Color.FromArgb(22, 0, 0, 0)))
            for (int i = Shadow; i >= 1; i--)
                g.FillRectangle(shadow, box.X + i, box.Y + i, box.Width, box.Height);
        using (var fill = new SolidBrush(Theme.Surface)) g.FillRectangle(fill, box);
        using var pen = new Pen(_focused ? Theme.Accent : Theme.FieldBorder, _focused ? 2 : 1);
        if (_focused) box.Inflate(-1, -1);
        g.DrawRectangle(pen, box);
    }
}

/// <summary>A check box drawn with a green box and white tick to match the theme.</summary>
internal sealed class ThemedCheckBox : CheckBox
{
    public ThemedCheckBox()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        AutoSize = false;
        Cursor = Cursors.Hand;
    }

    protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); FitSize(); }
    protected override void OnFontChanged(EventArgs e) { base.OnFontChanged(e); FitSize(); }

    void FitSize()
    {
        var text = TextRenderer.MeasureText(Text, Font);
        Size = new Size(18 + 6 + text.Width, Math.Max(20, text.Height + 2));
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Parent?.BackColor ?? Theme.Surface);
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        var box = new Rectangle(0, (Height - 16) / 2, 16, 16);
        if (Checked)
        {
            using var fill = new SolidBrush(Theme.Accent);
            g.FillRectangle(fill, box);
            using var tick = new Pen(Color.White, 2f);
            g.DrawLines(tick, new[] { new Point(box.X + 3, box.Y + 8), new Point(box.X + 6, box.Y + 11), new Point(box.X + 12, box.Y + 4) });
        }
        else
        {
            using var back = new SolidBrush(Theme.Surface);
            g.FillRectangle(back, box);
            using var pen = new Pen(Focused ? Theme.Accent : Theme.FieldBorder);
            g.DrawRectangle(pen, box);
        }
        var textRect = new Rectangle(box.Right + 6, 0, Width - box.Right - 6, Height);
        TextRenderer.DrawText(g, Text, Font, textRect, Enabled ? ForeColor : Theme.Muted,
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPadding);
    }
}
