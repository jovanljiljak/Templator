using System.Runtime.InteropServices;

namespace Templator;

/// <summary>
/// The main window: a borderless, rounded window with its own title bar.
/// The Templates tab lists every template; "New template" (or Edit) opens a second tab
/// with the template's name, text and hotkey.
/// </summary>
internal sealed class MainForm : Form
{
    readonly TemplateStore _store;
    readonly Action _templatesChanged;
    HashSet<HotkeyCombo> _failed = new();
    bool _paused;

    readonly PillTabs _tabs = new();
    readonly Panel _listPage = new() { Dock = DockStyle.Fill };
    readonly Panel _editPage = new() { Dock = DockStyle.Fill, Visible = false };

    // Templates tab
    readonly TemplateList _list = new();
    readonly RoundButton _create = new("+  New template", RoundButton.Kind.Primary);
    readonly RoundButton _edit = new("Edit");
    readonly RoundButton _delete = new("Delete", RoundButton.Kind.Danger);
    readonly RoundButton _up = new("↑");
    readonly RoundButton _down = new("↓");
    readonly ThemedCheckBox _startup = new() { Text = "Start with Windows", ForeColor = Theme.Muted };
    readonly Label _status = new() { AutoSize = true, ForeColor = Theme.Muted, Padding = new Padding(0, 6, 0, 0) };

    // Create / edit tab
    readonly Label _editTitle = new() { AutoSize = true, Font = Theme.Heading(16f), ForeColor = Theme.Text, Margin = new Padding(0, 0, 0, 6) };
    readonly TextBox _name = new() { BorderStyle = BorderStyle.None, Font = Theme.Ui(10.5f) };
    readonly TextBox _text = new()
    {
        Multiline = true, AcceptsReturn = true, AcceptsTab = true, BorderStyle = BorderStyle.None,
        MaxLength = 0, Font = Theme.Ui(10.5f),
    };
    readonly ThemedCheckBox _ctrl = new() { Text = "Ctrl" };
    readonly ThemedCheckBox _alt = new() { Text = "Alt" };
    readonly ThemedCheckBox _shift = new() { Text = "Shift" };
    readonly ThemedCheckBox _win = new() { Text = "Win" };
    readonly KeyPicker _key = new();
    readonly RoundButton _save = new("Create", RoundButton.Kind.Primary);
    readonly RoundButton _cancel = new("Cancel");

    /// <summary>The template being edited, or null when creating a new one.</summary>
    Template? _editing;
    /// <summary>When duplicating, the template the copy was made from.</summary>
    Template? _duplicateOf;

    readonly Action _toggleTheme;

    public MainForm(TemplateStore store, Icon icon, Action templatesChanged, Action toggleTheme)
    {
        _store = store;
        _templatesChanged = templatesChanged;
        _toggleTheme = toggleTheme;
        Text = "Templator";
        Icon = icon;
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(700, 540);
        Size = new Size(880, 640);
        Font = Theme.Ui(10f);
        ForeColor = Theme.Text;
        BackColor = Theme.Background;
        Padding = new Padding(6); // grab area for resizing
        DoubleBuffered = true;
        Theme.RoundWindow(this, 14);

        BuildListPage();
        BuildEditPage();

        _tabs.SetTabs("Templates");
        _tabs.TabClicked += i => { if (i == 0 && _editPage.Visible) CloseEditor(); };

        var tabRow = new Panel { Dock = DockStyle.Top, Height = 50, Padding = new Padding(0, 0, 0, 8) };
        _tabs.Location = new Point(0, 0);
        _create.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        tabRow.Controls.Add(_tabs);
        tabRow.Controls.Add(_create);
        tabRow.Resize += (_, _) => _create.Location = new Point(tabRow.Width - _create.Width, 3);

        var content = new Panel { Dock = DockStyle.Fill, Padding = new Padding(18, 4, 18, 14) };
        content.Controls.Add(_listPage);
        content.Controls.Add(_editPage);
        content.Controls.Add(tabRow);

        Controls.Add(content);
        Controls.Add(BuildTitleBar(icon));

        Theme.ApplyScrollbars(_list);
                RefreshList();
    }

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.Style |= 0x00020000; // WS_MINIMIZEBOX, so the taskbar button can minimize and restore
            cp.ClassStyle |= Theme.ShadowClassStyle;
            return cp;
        }
    }

    // ---------- window chrome ----------

    [DllImport("user32.dll")] static extern bool ReleaseCapture();
    [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

    Control BuildTitleBar(Icon icon)
    {
        var bar = new Panel { Dock = DockStyle.Top, Height = 70, Padding = new Padding(18, 10, 8, 0) };

        var logo = new PictureBox { Size = new Size(30, 30), Location = new Point(18, 16), SizeMode = PictureBoxSizeMode.Zoom };
        logo.Image = AppIcon.CreateBitmap(30);
        var title = new Label { Text = "Templator", AutoSize = true, Font = Theme.Heading(17f), ForeColor = Theme.Text, Location = new Point(56, 10) };
        var subtitle = new Label { Text = "Paste saved text anywhere with a hotkey.", AutoSize = true, ForeColor = Theme.Muted, Font = Theme.Ui(9f), Location = new Point(58, 40) };

        var close = new RoundButton("✕", RoundButton.Kind.Ghost) { Size = new Size(38, 34), Anchor = AnchorStyles.Top | AnchorStyles.Right };
        var minimize = new RoundButton("—", RoundButton.Kind.Ghost) { Size = new Size(38, 34), Anchor = AnchorStyles.Top | AnchorStyles.Right };
        var theme = new RoundButton(Theme.IsDark ? "☀" : "☾", RoundButton.Kind.Ghost) { Size = new Size(38, 34), Anchor = AnchorStyles.Top | AnchorStyles.Right };
        theme.Font = new Font("Segoe UI Symbol", 12f);
        new ToolTip().SetToolTip(theme, Theme.IsDark ? "Switch to light theme" : "Switch to dark theme");
        theme.Click += (_, _) => BeginInvoke(_toggleTheme); // after the click finishes, since the window is rebuilt
        close.TabStop = minimize.TabStop = theme.TabStop = false;
        close.Click += (_, _) => Close();
        minimize.Click += (_, _) => WindowState = FormWindowState.Minimized;
        bar.Resize += (_, _) =>
        {
            close.Location = new Point(bar.Width - 46, 10);
            minimize.Location = new Point(bar.Width - 88, 10);
            theme.Location = new Point(bar.Width - 136, 10);
        };

        bar.Controls.AddRange(new Control[] { logo, title, subtitle, close, minimize, theme });
        foreach (Control c in new Control[] { bar, logo, title, subtitle })
            c.MouseDown += (_, e) =>
            {
                if (e.Button != MouseButtons.Left) return;
                ReleaseCapture();
                SendMessage(Handle, 0xA1, (IntPtr)2, IntPtr.Zero); // drag the window by its title bar
            };
        return bar;
    }

    protected override void WndProc(ref Message m)
    {
        const int WM_NCHITTEST = 0x84;
        base.WndProc(ref m);
        if (m.Msg != WM_NCHITTEST || WindowState != FormWindowState.Normal) return;

        // Let the edges of the borderless window resize it.
        var p = PointToClient(new Point((short)((long)m.LParam & 0xFFFF), (short)(((long)m.LParam >> 16) & 0xFFFF)));
        const int grip = 8;
        bool left = p.X < grip, right = p.X >= Width - grip, top = p.Y < grip, bottom = p.Y >= Height - grip;
        int hit = (top, bottom, left, right) switch
        {
            (true, _, true, _) => 13,  // HTTOPLEFT
            (true, _, _, true) => 14,  // HTTOPRIGHT
            (_, true, true, _) => 16,  // HTBOTTOMLEFT
            (_, true, _, true) => 17,  // HTBOTTOMRIGHT
            (true, _, _, _) => 12,     // HTTOP
            (_, true, _, _) => 15,     // HTBOTTOM
            (_, _, true, _) => 10,     // HTLEFT
            (_, _, _, true) => 11,     // HTRIGHT
            _ => 0,
        };
        if (hit != 0) m.Result = (IntPtr)hit;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        // Thin outline around the window.
        Theme.DrawRound(e.Graphics, Theme.FieldBorder, new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), 14);
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        Invalidate();
    }

    // ---------- layout ----------

    void BuildListPage()
    {
        _list.SelectedIndexChanged += (_, _) => UpdateButtons();
        _list.DoubleClick += (_, _) => { if (Selected is { } t) OpenEditor(t); };
        _list.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Delete) DeleteTemplate();
            if (e.KeyCode == Keys.Enter && Selected is { } t) OpenEditor(t);
            if (e.KeyCode == Keys.F2) RenameSelected();
            if (e.KeyCode == Keys.C && e.Control) CopySelectedText();
        };
        _list.ContextMenuStrip = BuildRowMenu();
        _list.MouseDown += (_, e) =>
        {
            // Right-click selects the row under the mouse before the menu opens.
            if (e.Button != MouseButtons.Right) return;
            var hit = _list.HitTest(e.Location).Item;
            if (hit != null) { _list.SelectedItems.Clear(); hit.Selected = true; hit.Focused = true; }
        };

        _up.FitToText(42);
        _down.FitToText(42);
        _create.Click += (_, _) => OpenEditor(null);
        _edit.Click += (_, _) => { if (Selected is { } t) OpenEditor(t); };
        _delete.Click += (_, _) => DeleteTemplate();
        _up.Click += (_, _) => MoveSelected(-1);
        _down.Click += (_, _) => MoveSelected(+1);

        var tips = new ToolTip();
        tips.SetToolTip(_up, "Move up (order in the pick list)");
        tips.SetToolTip(_down, "Move down (order in the pick list)");

        var toolbar = Flow(_edit, _delete, Spacer(10), _up, _down);
        toolbar.Dock = DockStyle.Top;
        toolbar.Padding = new Padding(0, 0, 0, 10);

        var card = new Card { Dock = DockStyle.Fill, Padding = new Padding(10, 8, 10, 8) };
        card.Controls.Add(_list);

        _startup.Checked = Startup.IsEnabled;
        _startup.CheckedChanged += (_, _) => Startup.SetEnabled(_startup.Checked);
        var footer = new Panel { Dock = DockStyle.Bottom, Height = 40 };
        _status.Location = new Point(2, 8);
        _startup.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        footer.Controls.Add(_status);
        footer.Controls.Add(_startup);
        footer.Resize += (_, _) => _startup.Location = new Point(footer.Width - _startup.Width - 2, 13);

        _listPage.Controls.Add(card);
        _listPage.Controls.Add(toolbar);
        _listPage.Controls.Add(footer);
    }

    void BuildEditPage()
    {
        _save.FitToText(110);
        _cancel.FitToText(96);
        _save.Click += (_, _) => SaveEditor();
        _cancel.Click += (_, _) => CloseEditor();

        var plus = new Label { Text = "+", AutoSize = true, Font = Theme.UiSemibold(11f), ForeColor = Theme.Muted };
        var hotkeyRow = Flow(_ctrl, _alt, _shift, _win, plus, _key);
        foreach (var cb in new[] { _ctrl, _alt, _shift, _win }) cb.Margin = new Padding(0, 9, 18, 0);
        plus.Margin = new Padding(0, 7, 10, 0);
        _key.Margin = new Padding(0);

        var hint = new Label
        {
            Text = "Templates that share a hotkey show up in a small pick list when you press it.",
            AutoSize = true, ForeColor = Theme.Muted, Font = Theme.Ui(9f), Margin = new Padding(0, 6, 0, 0),
        };
        var buttons = Flow(_save, _cancel);
        buttons.Margin = new Padding(0, 18, 0, 0);

        var nameField = new Field(_name) { Dock = DockStyle.Fill };
        var textField = new Field(_text) { Dock = DockStyle.Fill };
        textField.Controls.Add(new ThinScrollBar(_text)); // themed scroll thumb instead of the Windows scroll bar

        var form = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, BackColor = Theme.Surface };
        void Row(Control c, bool fill = false)
        {
            form.RowStyles.Add(fill ? new RowStyle(SizeType.Percent, 100) : new RowStyle(SizeType.AutoSize));
            form.Controls.Add(c, 0, form.RowCount++);
        }
        Row(_editTitle);
        Row(Caption("Template name"));
        Row(nameField);
        Row(Caption("Template text"));
        Row(textField, fill: true);
        Row(Caption("Hotkey"));
        Row(hotkeyRow);
        Row(hint);
        Row(buttons);

        var card = new Card { Dock = DockStyle.Fill, Padding = new Padding(26, 20, 26, 22) };
        card.Controls.Add(form);
        _editPage.Controls.Add(card);
    }

    static Label Caption(string text) => new()
    {
        Text = text, AutoSize = true, Font = Theme.UiSemibold(10f), ForeColor = Theme.Text, Margin = new Padding(0, 14, 0, 6),
    };

    static Control Spacer(int width) => new Panel { Width = width, Height = 1 };

    static FlowLayoutPanel Flow(params Control[] controls)
    {
        var p = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0) };
        foreach (var c in controls) c.Margin = new Padding(0, 0, 8, 0);
        p.Controls.AddRange(controls);
        return p;
    }

    // ---------- called by TrayApp ----------

    public void SyncStartupCheckbox() => _startup.Checked = Startup.IsEnabled;

    /// <summary>Shows which hotkeys Windows refused and whether hotkeys are paused.</summary>
    public void SetHotkeyStatus(HashSet<HotkeyCombo> failed, bool paused)
    {
        _failed = failed;
        _paused = paused;
        RefreshList();
    }

    // ---------- templates tab ----------

    /// <summary>The selected row's template. Each row carries its template, so this stays
    /// correct even while the list is being rebuilt after a delete.</summary>
    Template? Selected =>
        _list.SelectedItems.Count == 1 && _list.SelectedItems[0].Tag is Template t && _store.Templates.Contains(t) ? t : null;

    void RefreshList(Template? select = null)
    {
        select ??= Selected;
        _list.BeginUpdate();
        _list.Items.Clear();
        foreach (var t in _store.Templates)
        {
            var preview = t.Text.Replace("\r\n", " ⏎ ").Replace("\n", " ⏎ ");
            bool failed = _failed.Contains(t.Combo);
            var item = new ListViewItem(new[] { t.DisplayName, t.Combo + (failed ? "  (in use)" : ""), preview }) { Tag = t };
            if (failed)
                item.ToolTipText = "This hotkey is already used by Windows or another app. Edit the template and pick another key.";
            _list.Items.Add(item);
            if (t == select)
            {
                item.Selected = true;
                item.EnsureVisible();
            }
        }
        _list.Failed = _failed;
        _list.EndUpdate();
        UpdateButtons();

        int shared = _store.Templates.GroupBy(t => t.Combo).Count(g => g.Count() > 1);
        _status.ForeColor = Theme.Muted;
        if (_paused)
            _status.Text = "Hotkeys are paused. Right-click the tray icon to resume.";
        else if (_failed.Count > 0)
        {
            _status.ForeColor = Theme.Danger;
            _status.Text = "Already in use elsewhere: " + string.Join(", ", _failed) + ". Pick another key.";
        }
        else if (_store.Templates.Count == 0)
            _status.Text = "No templates yet. Click \"New template\" to add one.";
        else
            _status.Text = $"{_store.Templates.Count} templates" + (shared > 0 ? $" · {shared} hotkeys open a pick list" : "");
    }

    void UpdateButtons()
    {
        bool has = Selected != null;
        _edit.Enabled = _delete.Enabled = _up.Enabled = _down.Enabled = has;
    }

    ContextMenuStrip BuildRowMenu()
    {
        var menu = new ContextMenuStrip();
        WarmMenuRenderer.Style(menu);
        var edit = new ToolStripMenuItem("Edit", null, (_, _) => { if (Selected is { } t) OpenEditor(t); }) { ShortcutKeyDisplayString = "Enter" };
        var rename = new ToolStripMenuItem("Rename", null, (_, _) => RenameSelected()) { ShortcutKeyDisplayString = "F2" };
        var duplicate = new ToolStripMenuItem("Duplicate", null, (_, _) => DuplicateSelected());
        var delete = new ToolStripMenuItem("Delete", null, (_, _) => DeleteTemplate()) { ShortcutKeyDisplayString = "Del", ForeColor = Theme.Danger };
        menu.Items.AddRange(new ToolStripItem[] { edit, rename, duplicate, new ToolStripSeparator(), delete });
        menu.Opening += (_, e) => { if (Selected == null) e.Cancel = true; };
        return menu;
    }

    void RenameSelected()
    {
        if (Selected is not { } t) return;
        var name = ThemedDialog.Prompt(this, "Rename template", "The name shown in the list and in the pick list.", t.Label)?.Trim();
        if (string.IsNullOrEmpty(name) || name == t.Label) return;
        t.Label = name;
        Commit(t);
    }

    void CopySelectedText()
    {
        if (Selected is not { } t || string.IsNullOrEmpty(t.Text)) return;
        try
        {
            Clipboard.SetText(t.Text, TextDataFormat.UnicodeText);
            _status.ForeColor = Theme.Muted;
            _status.Text = $"Copied the text of \"{t.DisplayName}\".";
        }
        catch (ExternalException)
        {
            System.Media.SystemSounds.Beep.Play();
        }
    }

    /// <summary>
    /// Opens a new template prefilled from the selected one (same hotkey), so another template
    /// can be added to that hotkey. Nothing is saved until Create.
    /// </summary>
    void DuplicateSelected()
    {
        if (Selected is { } t) OpenEditor(t, asCopy: true);
    }

    void DeleteTemplate()
    {
        if (Selected is not { } t) return;
        if (!ThemedDialog.Confirm(this, "Delete template?",
                $"\"{t.DisplayName}\" ({t.Combo}) will be removed. This can't be undone.", "Delete", danger: true))
            return;
        _store.Templates.Remove(t);
        Commit(null);
    }

    void MoveSelected(int delta)
    {
        if (Selected is not { } t) return;
        int i = _store.Templates.IndexOf(t), j = i + delta;
        if (j < 0 || j >= _store.Templates.Count) return;
        (_store.Templates[i], _store.Templates[j]) = (_store.Templates[j], _store.Templates[i]);
        Commit(t);
    }

    // ---------- create / edit tab ----------

    void OpenEditor(Template? template, bool asCopy = false)
    {
        _editing = asCopy ? null : template;
        _duplicateOf = asCopy ? template : null;
        bool creating = _editing == null;
        _tabs.SetTabs("Templates", asCopy ? "Duplicate" : creating ? "New template" : "Edit template");
        _tabs.SelectedIndex = 1;
        _editTitle.Text = asCopy ? "Duplicate template" : creating ? "Create a new template" : "Edit template";
        _save.Text = creating ? "Create" : "Save";

        _name.Text = template == null ? "" : asCopy ? template.Label + " (copy)" : template.Label;
        _text.Text = (template?.Text ?? "").Replace("\r\n", "\n").Replace("\n", "\r\n");
        var mods = template?.Modifiers ?? (Mod.Ctrl | Mod.Shift);
        _ctrl.Checked = mods.HasFlag(Mod.Ctrl);
        _alt.Checked = mods.HasFlag(Mod.Alt);
        _shift.Checked = mods.HasFlag(Mod.Shift);
        _win.Checked = mods.HasFlag(Mod.Win);
        _key.SelectedKey = template?.Key;

        _create.Visible = false;
        _listPage.Visible = false;
        _editPage.Visible = true;
        _name.Focus();
        if (asCopy) _name.SelectAll();
    }

    /// <summary>What is open in the editor, so a theme switch can bring it back unchanged.</summary>
    public sealed record EditorSnapshot(Template? Editing, Template? DuplicateOf, string Name, string Text, Mod Mods, Keys? Key);

    public EditorSnapshot? SaveEditorState() =>
        _editPage.Visible ? new(_editing, _duplicateOf, _name.Text, _text.Text, CheckedMods(), _key.SelectedKey) : null;

    public void RestoreEditorState(EditorSnapshot state)
    {
        if (state.Editing != null) OpenEditor(state.Editing);
        else if (state.DuplicateOf != null) OpenEditor(state.DuplicateOf, asCopy: true);
        else OpenEditor(null);
        _name.Text = state.Name;
        _text.Text = state.Text;
        _ctrl.Checked = state.Mods.HasFlag(Mod.Ctrl);
        _alt.Checked = state.Mods.HasFlag(Mod.Alt);
        _shift.Checked = state.Mods.HasFlag(Mod.Shift);
        _win.Checked = state.Mods.HasFlag(Mod.Win);
        _key.SelectedKey = state.Key;
        _name.SelectionStart = _name.TextLength;
    }

    Mod CheckedMods()
    {
        var mods = Mod.None;
        if (_ctrl.Checked) mods |= Mod.Ctrl;
        if (_alt.Checked) mods |= Mod.Alt;
        if (_shift.Checked) mods |= Mod.Shift;
        if (_win.Checked) mods |= Mod.Win;
        return mods;
    }

    void CloseEditor(Template? select = null)
    {
        _editing = null;
        _tabs.SetTabs("Templates");
        _tabs.SelectedIndex = 0;
        _editPage.Visible = false;
        _listPage.Visible = true;
        _create.Visible = true;
        RefreshList(select);
        _list.Focus();
    }

    void SaveEditor()
    {
        if (string.IsNullOrWhiteSpace(_name.Text)) { Warn("Give the template a name.", _name); return; }
        if (string.IsNullOrEmpty(_text.Text)) { Warn("Type the text this template should paste.", _text); return; }
        if (_key.SelectedKey is not { } key) { Warn("Choose the key for the hotkey.", _key); return; }

        var mods = CheckedMods();
        if (mods == Mod.None && !KeyChoices.IsFunctionKey(key))
        {
            Warn("Tick at least one of Ctrl, Alt, Shift or Win.\nOnly the F-keys can be used alone.", _ctrl);
            return;
        }

        var target = _editing ?? new Template();
        target.Label = _name.Text.Trim();
        target.Text = _text.Text;
        target.Modifiers = mods;
        target.Key = key;
        if (_editing == null)
        {
            // A duplicate goes right after its original, so they sit together in the pick list.
            int at = _duplicateOf == null ? -1 : _store.Templates.IndexOf(_duplicateOf);
            if (at >= 0) _store.Templates.Insert(at + 1, target);
            else _store.Templates.Add(target);
        }

        Commit(target);
        CloseEditor(target);
    }

    void Warn(string message, Control focus)
    {
        ThemedDialog.Notice(this, "Almost there", message);
        focus.Focus();
    }

    void Commit(Template? select)
    {
        try
        {
            _store.Save();
        }
        catch (Exception ex)
        {
            ThemedDialog.Notice(this, "Could not save templates", ex.Message);
        }
        _templatesChanged(); // re-registers hotkeys and calls SetHotkeyStatus
        RefreshList(select);
    }

}

/// <summary>The template table: soft header, tall rows, rounded highlight on the selected row.</summary>
internal sealed class TemplateList : ListView
{
    public HashSet<HotkeyCombo> Failed { get; set; } = new();

    public TemplateList()
    {
        Dock = DockStyle.Fill;
        View = View.Details;
        FullRowSelect = true;
        MultiSelect = false;
        HideSelection = false;
        BorderStyle = BorderStyle.None;
        ShowItemToolTips = true;
        HeaderStyle = ColumnHeaderStyle.Nonclickable;
        OwnerDraw = true;
        DoubleBuffered = true;
        BackColor = Theme.Surface;
        ForeColor = Theme.Text;
        SmallImageList = new ImageList { ImageSize = new Size(1, 38) }; // taller rows
        Columns.Add("Name", 220);
        Columns.Add("Hotkey", 170);
        Columns.Add("Text", 400);
        Resize += (_, _) => FitLastColumn();
    }

    void FitLastColumn()
    {
        int used = Columns[0].Width + Columns[1].Width;
        Columns[2].Width = Math.Max(120, ClientSize.Width - used - 2);
    }

    protected override void OnDrawColumnHeader(DrawListViewColumnHeaderEventArgs e)
    {
        using (var back = new SolidBrush(Theme.Surface)) e.Graphics.FillRectangle(back, e.Bounds);
        using (var line = new Pen(Theme.Border))
            e.Graphics.DrawLine(line, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
        if (e.ColumnIndex < 2)
            using (var divider = new Pen(Theme.Border))
                e.Graphics.DrawLine(divider, e.Bounds.Right - 1, e.Bounds.Top, e.Bounds.Right - 1, e.Bounds.Bottom);
        var r = new Rectangle(e.Bounds.X + 10, e.Bounds.Y, e.Bounds.Width - 10, e.Bounds.Height);
        using var font = Theme.UiSemibold(9f);
        TextRenderer.DrawText(e.Graphics, e.Header?.Text, font, r, Theme.Muted, TextFormatFlags.VerticalCenter | TextFormatFlags.Left);
    }

    // Everything is drawn per cell in OnDrawSubItem. Windows doesn't always ask for the whole row
    // and its cells together (for example on first paint or on hover), so drawing the row
    // background in OnDrawItem could paint over cell text that was already drawn.
    protected override void OnDrawItem(DrawListViewItemEventArgs e) { }

    protected override void OnDrawSubItem(DrawListViewSubItemEventArgs e)
    {
        if (e.Item is null || e.SubItem is null) return;
        var g = e.Graphics;

        // Cell 0 reports the whole row as its bounds, so limit it to the first column.
        var cell = e.Bounds;
        if (e.ColumnIndex == 0) cell.Width = Columns[0].Width;

        var state = g.Save();
        g.SetClip(cell);
        using (var back = new SolidBrush(Theme.Surface)) g.FillRectangle(back, cell);
        if (e.Item.Selected)
        {
            // One rounded highlight for the whole row, clipped to this cell.
            var row = e.Item.Bounds;
            Theme.FillRound(g, Theme.AccentLight, new RectangleF(row.X + 1, row.Y + 2, row.Width - 3, row.Height - 4), 9);
        }
        g.Restore(state);

        // Divider on the cell's right edge. Drawn with the cell, because Windows repaints
        // hovered rows on its own without a full paint of the list.
        if (e.ColumnIndex < 2)
            using (var divider = new Pen(Theme.Border))
                g.DrawLine(divider, cell.Right - 1, cell.Top, cell.Right - 1, cell.Bottom);

        var r = new Rectangle(cell.X + 10, cell.Y, cell.Width - 14, cell.Height);
        Color color = Theme.Text;
        Font font = Font;
        Font? owned = null;
        if (e.ColumnIndex == 0) font = owned = Theme.UiSemibold(10f);
        if (e.ColumnIndex == 2) color = Theme.Muted;
        if (e.ColumnIndex == 1 && e.Item.Tag is Template t && Failed.Contains(t.Combo)) color = Theme.Danger;
        TextRenderer.DrawText(g, e.SubItem.Text, font, r, color,
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        owned?.Dispose();
    }

    // After Windows paints the list, clear the empty area below the rows and draw the column
    // dividers from top to bottom, so the lines look the same with or without templates.
    protected override void WndProc(ref Message m)
    {
        base.WndProc(ref m);
        if (m.Msg != 0x000F || Columns.Count < 3) return; // WM_PAINT
        using var g = CreateGraphics();
        int top = HeaderHeight();
        int rowsBottom = Items.Count > 0 ? Items[Items.Count - 1].Bounds.Bottom : top;
        if (rowsBottom < ClientSize.Height)
            using (var back = new SolidBrush(Theme.Surface))
                g.FillRectangle(back, 0, rowsBottom, ClientSize.Width, ClientSize.Height - rowsBottom);
        using var pen = new Pen(Theme.Border);
        int x = 0;
        for (int i = 0; i < 2; i++)
        {
            x += Columns[i].Width;
            g.DrawLine(pen, x - 1, top, x - 1, ClientSize.Height);
        }
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);

    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    struct RECT { public int Left, Top, Right, Bottom; }

    int HeaderHeight()
    {
        var header = SendMessage(Handle, 0x101F, IntPtr.Zero, IntPtr.Zero); // LVM_GETHEADER
        return header != IntPtr.Zero && GetWindowRect(header, out var r) ? r.Bottom - r.Top : 0;
    }

    // Repaint whole rows when the selection changes so the highlight never goes stale.
    protected override void OnSelectedIndexChanged(EventArgs e)
    {
        base.OnSelectedIndexChanged(e);
        Invalidate();
    }
}
