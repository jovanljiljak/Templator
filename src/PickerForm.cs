namespace Templator;

/// <summary>
/// The small pop-up list shown at the cursor when several templates share one hotkey.
/// Pick with a click, Enter, or the number keys 1-9. Esc or clicking away closes it.
/// </summary>
internal sealed class PickerForm : Form
{
    readonly IReadOnlyList<Template> _templates;
    readonly ListBox _list;
    readonly System.Windows.Forms.Timer _timeout = new() { Interval = 30_000 };

    public Template? Chosen { get; private set; }

    public PickerForm(IReadOnlyList<Template> templates, HotkeyCombo combo, Point anchor)
    {
        _templates = templates;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.Manual;
        KeyPreview = true;
        BackColor = SystemColors.ControlDark;
        Padding = new Padding(1);
        Text = "Templator " + combo;

        var header = new Label
        {
            Dock = DockStyle.Top,
            Text = combo.ToString(),
            ForeColor = SystemColors.GrayText,
            BackColor = SystemColors.Window,
            Padding = new Padding(6, 4, 6, 2),
            AutoSize = false,
            Height = 22,
            Font = new Font(SystemFonts.MenuFont ?? Font, FontStyle.Regular),
        };

        _list = new ListBox
        {
            Dock = DockStyle.Fill,
            BorderStyle = BorderStyle.None,
            IntegralHeight = false,
            Font = SystemFonts.MenuFont ?? Font,
            ItemHeight = 24,
            DrawMode = DrawMode.OwnerDrawFixed,
        };
        for (int i = 0; i < templates.Count; i++)
            _list.Items.Add((i < 9 ? $"{i + 1}.  " : "     ") + templates[i].DisplayName);
        _list.SelectedIndex = 0;
        _list.DrawItem += DrawItem;
        _list.MouseClick += (_, e) => Pick(_list.IndexFromPoint(e.Location));
        _list.MouseMove += (_, e) =>
        {
            var i = _list.IndexFromPoint(e.Location);
            if (i >= 0 && i != _list.SelectedIndex) _list.SelectedIndex = i;
        };

        Controls.Add(_list);
        Controls.Add(header);

        int width = 200;
        foreach (var item in _list.Items)
            width = Math.Max(width, TextRenderer.MeasureText(item.ToString(), _list.Font).Width + 32);
        width = Math.Min(width, 520);
        int height = header.Height + _list.ItemHeight * Math.Min(templates.Count, 15) + 4;
        Size = new Size(width, height);

        // Keep the whole list on the screen the anchor is on.
        var area = Screen.FromPoint(anchor).WorkingArea;
        int x = Math.Clamp(anchor.X, area.Left, Math.Max(area.Left, area.Right - width));
        int y = anchor.Y + height > area.Bottom ? Math.Max(area.Top, anchor.Y - height - 24) : anchor.Y;
        Location = new Point(x, y);

        Deactivate += (_, _) => Close();
        _timeout.Tick += (_, _) => Close();
        _timeout.Start();
    }

    void DrawItem(object? sender, DrawItemEventArgs e)
    {
        if (e.Index < 0) return;
        bool selected = (e.State & DrawItemState.Selected) != 0;
        using var back = new SolidBrush(selected ? SystemColors.Highlight : SystemColors.Window);
        e.Graphics.FillRectangle(back, e.Bounds);
        var bounds = new Rectangle(e.Bounds.X + 6, e.Bounds.Y, e.Bounds.Width - 12, e.Bounds.Height);
        TextRenderer.DrawText(e.Graphics, _list.Items[e.Index].ToString(), _list.Font, bounds,
            selected ? SystemColors.HighlightText : SystemColors.WindowText,
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
    }

    protected override bool ShowWithoutActivation => false;

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.Escape) { Close(); return true; }
        if (keyData == Keys.Enter) { Pick(_list.SelectedIndex); return true; }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode is >= Keys.D1 and <= Keys.D9) Pick(e.KeyCode - Keys.D1);
        else if (e.KeyCode is >= Keys.NumPad1 and <= Keys.NumPad9) Pick(e.KeyCode - Keys.NumPad1);
        else { base.OnKeyDown(e); return; }
        e.Handled = true;
        e.SuppressKeyPress = true;
    }

    void Pick(int index)
    {
        if (index < 0 || index >= _templates.Count) return;
        Chosen = _templates[index];
        Close();
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        _timeout.Dispose();
        base.OnFormClosed(e);
    }
}
