namespace Templator;

/// <summary>
/// Small rounded dialogs in the app's style, used instead of the plain Windows message boxes:
/// confirm (delete), prompt (rename) and notice (validation and errors).
/// </summary>
internal sealed class ThemedDialog : Form
{
    readonly TextBox? _input;

    ThemedDialog(string title, string message, string okText, string? cancelText,
                 RoundButton.Kind okKind, string? inputValue)
    {
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        KeyPreview = true;
        BackColor = Theme.Surface;
        Font = Theme.Ui(10f);
        ForeColor = Theme.Text;
        DoubleBuffered = true;
        Padding = new Padding(26, 22, 26, 20);
        Width = 420;
        Theme.RoundWindow(this, 14);

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, AutoSize = true, BackColor = Theme.Surface };
        void Row(Control c)
        {
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.Controls.Add(c, 0, layout.RowCount++);
        }

        Row(new Label { Text = title, AutoSize = true, Font = Theme.Heading(14f), ForeColor = Theme.Text, Margin = new Padding(0, 0, 0, 8) });
        if (!string.IsNullOrEmpty(message))
            Row(new Label
            {
                Text = message, AutoSize = true, MaximumSize = new Size(Width - Padding.Horizontal, 0),
                ForeColor = Theme.Muted, Margin = new Padding(0, 0, 0, 6),
            });

        if (inputValue != null)
        {
            _input = new TextBox { BorderStyle = BorderStyle.None, Font = Theme.Ui(10.5f), Text = inputValue };
            Row(new Field(_input) { Dock = DockStyle.Fill, Margin = new Padding(0, 6, 0, 0) });
        }

        var ok = new RoundButton(okText, okKind);
        ok.FitToText(96);
        ok.Click += (_, _) => { DialogResult = DialogResult.OK; Close(); };
        var buttons = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.RightToLeft, AutoSize = true, Dock = DockStyle.Fill,
            WrapContents = false, Margin = new Padding(0, 20, 0, 0),
        };
        ok.Margin = new Padding(0);
        buttons.Controls.Add(ok);
        if (cancelText != null)
        {
            var cancel = new RoundButton(cancelText);
            cancel.FitToText(96);
            cancel.Margin = new Padding(0, 0, 8, 0);
            cancel.Click += (_, _) => { DialogResult = DialogResult.Cancel; Close(); };
            buttons.Controls.Add(cancel);
        }
        Row(buttons);

        Controls.Add(layout);
        var size = layout.GetPreferredSize(new Size(Width - Padding.Horizontal, 0));
        Height = size.Height + Padding.Vertical;

        Shown += (_, _) =>
        {
            if (_input != null) { _input.Focus(); _input.SelectAll(); }
            else ok.Focus();
        };
    }

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ClassStyle |= Theme.ShadowClassStyle;
            return cp;
        }
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.Escape) { DialogResult = DialogResult.Cancel; Close(); return true; }
        if (keyData == Keys.Enter) { DialogResult = DialogResult.OK; Close(); return true; }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        Theme.DrawRound(e.Graphics, Theme.FieldBorder, new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), 14);
    }

    /// <summary>Asks a yes/no question. Returns true if the user confirmed.</summary>
    public static bool Confirm(IWin32Window? owner, string title, string message, string confirmText, bool danger = false)
    {
        using var d = new ThemedDialog(title, message, confirmText, "Cancel",
            danger ? RoundButton.Kind.DangerSolid : RoundButton.Kind.Primary, null);
        return Show(d, owner) == DialogResult.OK;
    }

    /// <summary>Asks for one line of text. Returns null if cancelled.</summary>
    public static string? Prompt(IWin32Window? owner, string title, string message, string value, string okText = "Save")
    {
        using var d = new ThemedDialog(title, message, okText, "Cancel", RoundButton.Kind.Primary, value);
        return Show(d, owner) == DialogResult.OK ? d._input!.Text : null;
    }

    /// <summary>Shows a message with a single OK button.</summary>
    public static void Notice(IWin32Window? owner, string title, string message)
    {
        using var d = new ThemedDialog(title, message, "OK", null, RoundButton.Kind.Primary, null);
        Show(d, owner);
    }

    static DialogResult Show(ThemedDialog d, IWin32Window? owner)
    {
        if (owner == null) d.StartPosition = FormStartPosition.CenterScreen;
        return owner == null ? d.ShowDialog() : d.ShowDialog(owner);
    }
}
