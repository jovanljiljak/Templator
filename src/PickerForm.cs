namespace Templator;

/// <summary>
/// The pop-up shown at the cursor when several templates share one hotkey: a rounded card
/// with a numbered row per template (name and a one-line preview).
/// Pick with a click, Enter, or the number keys 1-9. Arrow keys move. Esc or clicking away closes it.
/// </summary>
internal sealed class PickerForm : Form
{
    const int Pad = 8, HeaderH = 38, RowH = 52, FooterH = 30, MaxVisible = 8, Radius = 14;

    readonly IReadOnlyList<Template> _templates;
    readonly HotkeyCombo _combo;
    readonly System.Windows.Forms.Timer _timeout = new() { Interval = 30_000 };
    readonly Font _title = Theme.UiSemibold(10f);
    readonly Font _body = Theme.Ui(9f);
    readonly Font _small = Theme.Ui(8.5f);
    readonly Font _badge = Theme.UiSemibold(9f);
    int _selected, _scroll;

    public Template? Chosen { get; private set; }

    public PickerForm(IReadOnlyList<Template> templates, HotkeyCombo combo, Point anchor)
    {
        _templates = templates;
        _combo = combo;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.Manual;
        KeyPreview = true;
        DoubleBuffered = true;
        BackColor = Theme.Surface;
        Text = "Templator " + combo;
        Theme.RoundWindow(this, Radius);

        int width = 340;
        foreach (var t in templates)
            width = Math.Max(width, TextRenderer.MeasureText(t.DisplayName, _title).Width + 110);
        width = Math.Min(width, 460);
        int height = HeaderH + RowH * Math.Min(templates.Count, MaxVisible) + FooterH + Pad * 2;
        Size = new Size(width, height);

        // Keep the whole card on the screen the anchor is on.
        var area = Screen.FromPoint(anchor).WorkingArea;
        int x = Math.Clamp(anchor.X, area.Left, Math.Max(area.Left, area.Right - width));
        int y = anchor.Y + height > area.Bottom ? Math.Max(area.Top, anchor.Y - height - 24) : anchor.Y;
        Location = new Point(x, y);

        Deactivate += (_, _) => CloseOnce();
        _timeout.Tick += (_, _) => CloseOnce();
        _timeout.Start();
    }

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ClassStyle |= Theme.ShadowClassStyle;
            cp.ExStyle |= 0x00000080; // WS_EX_TOOLWINDOW: keep it out of Alt+Tab
            return cp;
        }
    }

    protected override bool ShowWithoutActivation => false;

    Rectangle RowRect(int index) =>
        new(Pad, Pad + HeaderH + (index - _scroll) * RowH, Width - Pad * 2, RowH);

    int RowAt(Point p)
    {
        for (int i = _scroll; i < Math.Min(_templates.Count, _scroll + MaxVisible); i++)
            if (RowRect(i).Contains(p)) return i;
        return -1;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Theme.Surface);
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

        // Header: title and the hotkey as a soft chip.
        var header = new Rectangle(Pad + 10, Pad, Width - Pad * 2 - 20, HeaderH);
        TextRenderer.DrawText(g, "Choose a template", _title, header, Theme.Text, TextFormatFlags.VerticalCenter | TextFormatFlags.Left);
        var chipText = _combo.ToString();
        var chipSize = TextRenderer.MeasureText(chipText, _small);
        var chip = new Rectangle(header.Right - chipSize.Width - 16, header.Y + (HeaderH - 24) / 2, chipSize.Width + 16, 24);
        Theme.FillRound(g, Theme.Sunken, chip, 8);
        TextRenderer.DrawText(g, chipText, _small, chip, Theme.Text, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);

        // Rows.
        for (int i = _scroll; i < Math.Min(_templates.Count, _scroll + MaxVisible); i++)
        {
            var row = RowRect(i);
            bool sel = i == _selected;
            if (sel) Theme.FillRound(g, Theme.AccentLight, new RectangleF(row.X, row.Y + 2, row.Width, row.Height - 4), 10);

            var badge = new RectangleF(row.X + 10, row.Y + (RowH - 26) / 2f, 26, 26);
            Theme.FillRound(g, sel ? Theme.Accent : Theme.Sunken, badge, 7);
            if (i < 9)
                TextRenderer.DrawText(g, (i + 1).ToString(), _badge, Rectangle.Round(badge), sel ? Color.White : Theme.Muted,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);

            int textX = (int)badge.Right + 12;
            var titleRect = new Rectangle(textX, row.Y + 7, row.Right - textX - 10, 20);
            var bodyRect = new Rectangle(textX, row.Y + 27, row.Right - textX - 10, 18);
            var flags = TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;
            TextRenderer.DrawText(g, _templates[i].DisplayName, _title, titleRect, Theme.Text, flags);
            var preview = _templates[i].Text.Replace("\r\n", " ").Replace("\n", " ").Trim();
            TextRenderer.DrawText(g, preview, _body, bodyRect, Theme.Muted, flags);
        }

        // Footer hint.
        int fy = Height - Pad - FooterH;
        using (var line = new Pen(Theme.Border)) g.DrawLine(line, Pad + 6, fy, Width - Pad - 6, fy);
        var hint = _templates.Count > MaxVisible
            ? "↑↓ move · Enter paste · Esc close · scroll for more"
            : "↑↓ move · Enter or 1-9 paste · Esc close";
        TextRenderer.DrawText(g, hint, _small, new Rectangle(Pad + 10, fy, Width - Pad * 2 - 20, FooterH), Theme.Muted,
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left);

        // Outline (Windows 10 draws no border on borderless windows).
        Theme.DrawRound(g, Theme.FieldBorder, new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), Radius);
    }

    void Select(int index)
    {
        if (_templates.Count == 0) return;
        _selected = Math.Clamp(index, 0, _templates.Count - 1);
        if (_selected < _scroll) _scroll = _selected;
        if (_selected >= _scroll + MaxVisible) _scroll = _selected - MaxVisible + 1;
        Invalidate();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        int i = RowAt(e.Location);
        Cursor = i >= 0 ? Cursors.Hand : Cursors.Default;
        if (i >= 0 && i != _selected) Select(i);
    }

    protected override void OnMouseClick(MouseEventArgs e) => Pick(RowAt(e.Location));

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        int max = Math.Max(0, _templates.Count - MaxVisible);
        _scroll = Math.Clamp(_scroll - Math.Sign(e.Delta), 0, max);
        Invalidate();
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        switch (keyData)
        {
            case Keys.Escape: CloseOnce(); return true;
            case Keys.Enter: Pick(_selected); return true;
            case Keys.Up: Select(_selected - 1); return true;
            case Keys.Down: Select(_selected + 1); return true;
            case Keys.Tab: Select((_selected + 1) % _templates.Count); return true;
        }
        if (keyData is >= Keys.D1 and <= Keys.D9) { Pick(keyData - Keys.D1); return true; }
        if (keyData is >= Keys.NumPad1 and <= Keys.NumPad9) { Pick(keyData - Keys.NumPad1); return true; }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    void Pick(int index)
    {
        if (index < 0 || index >= _templates.Count) return;
        if (_closing) return;
        Chosen = _templates[index];
        CloseOnce();
    }

    bool _closing;

    void CloseOnce()
    {
        if (_closing) return;
        _closing = true;
        _timeout.Stop();
        Close();
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        _closing = true;
        _timeout.Dispose();
        _title.Dispose();
        _body.Dispose();
        _small.Dispose();
        _badge.Dispose();
        base.OnFormClosed(e);
    }
}
