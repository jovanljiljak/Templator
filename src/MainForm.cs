namespace Templator;

/// <summary>
/// The main window. The Templates tab lists every template; "Create new template" (or Edit)
/// opens a second tab with the template's name, text and hotkey.
/// </summary>
internal sealed class MainForm : Form
{
    static readonly Color Accent = Theme.Accent;
    static readonly Color AccentDark = Theme.AccentDark;
    static readonly Color Surface = Theme.Surface;
    static readonly Color Background = Theme.Background;
    static readonly Color Border = Theme.Border;
    static readonly Color Muted = Theme.Muted;
    static readonly Color Danger = Theme.Danger;

    readonly TemplateStore _store;
    readonly Action _templatesChanged;
    HashSet<HotkeyCombo> _failed = new();
    bool _paused, _closingEditor;

    readonly TabControl _tabs = new()
    {
        Dock = DockStyle.Fill, DrawMode = TabDrawMode.OwnerDrawFixed, SizeMode = TabSizeMode.Fixed,
        ItemSize = new Size(170, 34),
    };
    readonly TabPage _listTab = new("Templates") { BackColor = Background, Padding = new Padding(16) };
    readonly TabPage _editTab = new("New template") { BackColor = Background, Padding = new Padding(16) };

    // Templates tab
    readonly ListView _list = new()
    {
        Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, MultiSelect = false,
        HideSelection = false, BorderStyle = BorderStyle.None, ShowItemToolTips = true,
        HeaderStyle = ColumnHeaderStyle.Nonclickable,
    };
    readonly Button _create = new() { Text = "+  Create new template" };
    readonly Button _edit = new() { Text = "Edit" };
    readonly Button _delete = new() { Text = "Delete" };
    readonly Button _up = new() { Text = "↑" };
    readonly Button _down = new() { Text = "↓" };
    readonly ThemedCheckBox _startup = new() { Text = "Start with Windows", ForeColor = Muted };
    readonly Label _status = new() { AutoSize = true, ForeColor = Muted, Padding = new Padding(0, 4, 0, 0) };

    // Create / edit tab
    readonly Label _editTitle = new() { AutoSize = true, Font = new Font("Segoe UI Semibold", 14f), Margin = new Padding(0, 0, 0, 8) };
    readonly TextBox _name = new() { Dock = DockStyle.Fill, BorderStyle = BorderStyle.FixedSingle };
    readonly TextBox _text = new()
    {
        Dock = DockStyle.Fill, Multiline = true, AcceptsReturn = true, AcceptsTab = true,
        ScrollBars = ScrollBars.Vertical, MaxLength = 0, BorderStyle = BorderStyle.FixedSingle,
    };
    readonly ThemedCheckBox _ctrl = new() { Text = "Ctrl" };
    readonly ThemedCheckBox _alt = new() { Text = "Alt" };
    readonly ThemedCheckBox _shift = new() { Text = "Shift" };
    readonly ThemedCheckBox _win = new() { Text = "Win" };
    readonly ComboBox _key = new()
    {
        DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat, DrawMode = DrawMode.OwnerDrawFixed,
        ItemHeight = 22, MaxDropDownItems = 14,
    };
    readonly Button _save = new() { Text = "Create" };
    readonly Button _cancel = new() { Text = "Cancel" };

    /// <summary>The template being edited, or null when creating a new one.</summary>
    Template? _editing;

    public MainForm(TemplateStore store, Icon icon, Action templatesChanged)
    {
        _store = store;
        _templatesChanged = templatesChanged;
        Text = "Templator";
        Icon = icon;
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(680, 520);
        Size = new Size(860, 620);
        Font = new Font("Segoe UI", 10f);
        BackColor = Background;

        BuildListTab();
        BuildEditTab();

        _tabs.DrawItem += DrawTab;
        _tabs.TabPages.Add(_listTab);
        _tabs.Selecting += (_, e) =>
        {
            // Clicking back to the Templates tab while editing works like Cancel.
            if (!_closingEditor && e.TabPage == _listTab && _tabs.TabPages.Contains(_editTab))
                BeginInvoke(() => CloseEditor());
        };

        var header = new Panel { Dock = DockStyle.Top, Height = 66, BackColor = Surface };
        header.Controls.Add(new Label
        {
            Text = "Paste saved text anywhere with a hotkey.", AutoSize = true, ForeColor = Muted,
            Location = new Point(20, 38),
        });
        header.Controls.Add(new Label
        {
            Text = "Templator", AutoSize = true, Font = new Font("Segoe UI Semibold", 15f),
            Location = new Point(18, 8),
        });

        Controls.Add(_tabs);
        Controls.Add(header);

        RefreshList();
    }

    // ---------- layout ----------

    void BuildListTab()
    {
        _list.Columns.Add("Template name", 220);
        _list.Columns.Add("Hotkey", 160);
        _list.Columns.Add("Text", 400);
        _list.SmallImageList = new ImageList { ImageSize = new Size(1, 30) }; // taller rows
        _list.SelectedIndexChanged += (_, _) => UpdateButtons();
        _list.DoubleClick += (_, _) => { if (Selected is { } t) OpenEditor(t); };
        _list.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Delete) DeleteTemplate();
            if (e.KeyCode == Keys.Enter && Selected is { } t) OpenEditor(t);
        };
        _list.Resize += (_, _) => FitLastColumn();

        StylePrimary(_create);
        StyleSecondary(_edit);
        StyleSecondary(_delete);
        StyleSecondary(_up);
        StyleSecondary(_down);
        _delete.ForeColor = Danger;

        _create.Click += (_, _) => OpenEditor(null);
        _edit.Click += (_, _) => { if (Selected is { } t) OpenEditor(t); };
        _delete.Click += (_, _) => DeleteTemplate();
        _up.Click += (_, _) => MoveSelected(-1);
        _down.Click += (_, _) => MoveSelected(+1);

        var tips = new ToolTip();
        tips.SetToolTip(_up, "Move up (order in the pick list)");
        tips.SetToolTip(_down, "Move down (order in the pick list)");

        var toolbar = Flow(_create, _edit, _delete, Spacer(16), _up, _down);
        toolbar.Margin = new Padding(0, 0, 0, 12);

        _startup.Checked = Startup.IsEnabled;
        _startup.CheckedChanged += (_, _) => Startup.SetEnabled(_startup.Checked);
        var footer = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, AutoSize = true, Margin = new Padding(0, 10, 0, 0) };
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        footer.Controls.Add(_status, 0, 0);
        footer.Controls.Add(_startup, 1, 0);

        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1 };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.Controls.Add(toolbar, 0, 0);
        root.Controls.Add(Card(_list), 0, 1);
        root.Controls.Add(footer, 0, 2);
        _listTab.Controls.Add(root);
    }

    void BuildEditTab()
    {
        foreach (var k in KeyChoices.All) _key.Items.Add(new KeyItem(k));
        StylePrimary(_save);
        StyleSecondary(_cancel);
        _save.Click += (_, _) => SaveEditor();
        _cancel.Click += (_, _) => CloseEditor();

        _key.DrawItem += DrawKeyItem;
        var keyBox = new ShadowBox(_key, 130);
        var plus = new Label { Text = "+", AutoSize = true, Font = new Font("Segoe UI Semibold", 11f) };
        var hotkeyRow = Flow(_ctrl, _alt, _shift, _win, plus, keyBox);
        foreach (var cb in new[] { _ctrl, _alt, _shift, _win }) cb.Margin = new Padding(0, 7, 14, 0);
        plus.Margin = new Padding(0, 5, 8, 0);
        keyBox.Margin = new Padding(0);
        var hint = new Label
        {
            Text = "Templates that share a hotkey show up in a small pick list when you press it.",
            AutoSize = true, ForeColor = Muted, Margin = new Padding(0, 4, 0, 0),
        };
        var buttons = Flow(_save, _cancel);
        buttons.Margin = new Padding(0, 18, 0, 0);

        var form = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, BackColor = Surface, Padding = new Padding(20) };
        void Row(Control c, SizeType size = SizeType.AutoSize)
        {
            form.RowStyles.Add(size == SizeType.Percent ? new RowStyle(SizeType.Percent, 100) : new RowStyle(SizeType.AutoSize));
            form.Controls.Add(c, 0, form.RowCount++);
        }
        Row(_editTitle);
        Row(Caption("Template name"));
        Row(_name);
        Row(Caption("Template text"));
        Row(_text, SizeType.Percent);
        Row(Caption("Hotkey"));
        Row(hotkeyRow);
        Row(hint);
        Row(buttons);

        var border = new Panel { Dock = DockStyle.Fill, BackColor = Border, Padding = new Padding(1) };
        border.Controls.Add(form);
        _editTab.Controls.Add(border);
    }

    void DrawKeyItem(object? sender, DrawItemEventArgs e)
    {
        bool selected = (e.State & DrawItemState.Selected) != 0 && (e.State & DrawItemState.ComboBoxEdit) == 0;
        using var back = new SolidBrush(selected ? Accent : Surface);
        e.Graphics.FillRectangle(back, e.Bounds);
        if (e.Index < 0) return;
        var r = new Rectangle(e.Bounds.X + 6, e.Bounds.Y, e.Bounds.Width - 6, e.Bounds.Height);
        TextRenderer.DrawText(e.Graphics, _key.Items[e.Index]!.ToString(), _key.Font, r,
            selected ? Color.White : Color.Black, TextFormatFlags.VerticalCenter | TextFormatFlags.Left);
    }

    static Label Caption(string text) => new()
    {
        Text = text, AutoSize = true, Font = new Font("Segoe UI Semibold", 10f), Margin = new Padding(0, 12, 0, 4),
    };

    static Control Spacer(int width) => new Panel { Width = width, Height = 1 };

    static FlowLayoutPanel Flow(params Control[] controls)
    {
        var p = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Dock = DockStyle.Fill, Margin = new Padding(0) };
        foreach (var c in controls) c.Margin = new Padding(0, 0, 8, 0);
        p.Controls.AddRange(controls);
        return p;
    }

    /// <summary>A white panel with a thin border around one control.</summary>
    static Panel Card(Control content)
    {
        var inner = new Panel { Dock = DockStyle.Fill, BackColor = Surface, Padding = new Padding(4) };
        inner.Controls.Add(content);
        var outer = new Panel { Dock = DockStyle.Fill, BackColor = Border, Padding = new Padding(1), Margin = new Padding(0) };
        outer.Controls.Add(inner);
        return outer;
    }

    static void StylePrimary(Button b)
    {
        b.FlatStyle = FlatStyle.Flat;
        b.FlatAppearance.BorderSize = 0;
        b.FlatAppearance.MouseOverBackColor = AccentDark;
        b.FlatAppearance.MouseDownBackColor = AccentDark;
        b.BackColor = Accent;
        b.ForeColor = Color.White;
        b.Font = new Font("Segoe UI Semibold", 10f);
        b.AutoSize = true;
        b.Padding = new Padding(14, 5, 14, 5);
        b.Cursor = Cursors.Hand;
        b.UseVisualStyleBackColor = false;
    }

    static void StyleSecondary(Button b)
    {
        b.FlatStyle = FlatStyle.Flat;
        b.FlatAppearance.BorderColor = Border;
        b.FlatAppearance.MouseOverBackColor = Theme.AccentLight;
        b.BackColor = Surface;
        b.AutoSize = true;
        b.Padding = new Padding(10, 5, 10, 5);
        b.Cursor = Cursors.Hand;
        b.UseVisualStyleBackColor = false;
    }

    void DrawTab(object? sender, DrawItemEventArgs e)
    {
        var page = _tabs.TabPages[e.Index];
        bool selected = e.Index == _tabs.SelectedIndex;
        var r = _tabs.GetTabRect(e.Index);
        using var back = new SolidBrush(selected ? Background : Color.FromArgb(228, 232, 236));
        e.Graphics.FillRectangle(back, r);
        if (selected)
        {
            using var bar = new SolidBrush(Accent);
            e.Graphics.FillRectangle(bar, r.X, r.Bottom - 3, r.Width, 3);
        }
        using var font = new Font("Segoe UI", 10f, selected ? FontStyle.Bold : FontStyle.Regular);
        TextRenderer.DrawText(e.Graphics, page.Text, font, r, selected ? Color.Black : Muted,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
    }

    void FitLastColumn()
    {
        if (_list.Columns.Count < 3) return;
        int used = _list.Columns[0].Width + _list.Columns[1].Width;
        _list.Columns[2].Width = Math.Max(120, _list.ClientSize.Width - used - 4);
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
            var item = new ListViewItem(new[] { t.DisplayName, t.Combo.ToString(), preview }) { UseItemStyleForSubItems = false, Tag = t };
            item.SubItems[0].Font = new Font(_list.Font, FontStyle.Bold);
            item.SubItems[1].ForeColor = Accent;
            item.SubItems[2].ForeColor = Muted;
            if (_failed.Contains(t.Combo))
            {
                item.SubItems[1].ForeColor = Danger;
                item.SubItems[1].Text += "  (in use)";
                item.ToolTipText = "This hotkey is already used by Windows or another app. Edit the template and pick another key.";
            }
            _list.Items.Add(item);
            if (t == select)
            {
                item.Selected = true;
                item.EnsureVisible();
            }
        }
        _list.EndUpdate();
        FitLastColumn();
        UpdateButtons();

        int shared = _store.Templates.GroupBy(t => t.Combo).Count(g => g.Count() > 1);
        _status.ForeColor = Muted;
        if (_paused)
            _status.Text = "Hotkeys are paused. Right-click the tray icon to resume.";
        else if (_failed.Count > 0)
        {
            _status.ForeColor = Danger;
            _status.Text = "Already in use elsewhere: " + string.Join(", ", _failed) + ". Pick another key.";
        }
        else if (_store.Templates.Count == 0)
            _status.Text = "No templates yet. Click \"Create new template\" to add one.";
        else
            _status.Text = $"{_store.Templates.Count} templates" + (shared > 0 ? $" · {shared} hotkeys open a pick list" : "");
    }

    void UpdateButtons()
    {
        bool has = Selected != null;
        _edit.Enabled = _delete.Enabled = _up.Enabled = _down.Enabled = has;
    }

    void DeleteTemplate()
    {
        if (Selected is not { } t) return;
        var answer = MessageBox.Show(this, $"Delete \"{t.DisplayName}\" ({t.Combo})?", "Templator",
            MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2);
        if (answer != DialogResult.Yes) return;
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

    void OpenEditor(Template? template)
    {
        _editing = template;
        bool creating = template == null;
        _editTab.Text = creating ? "New template" : "Edit template";
        _editTitle.Text = creating ? "Create a new template" : "Edit template";
        _save.Text = creating ? "Create" : "Save";

        _name.Text = template?.Label ?? "";
        _text.Text = (template?.Text ?? "").Replace("\r\n", "\n").Replace("\n", "\r\n");
        var mods = template?.Modifiers ?? (Mod.Ctrl | Mod.Shift);
        _ctrl.Checked = mods.HasFlag(Mod.Ctrl);
        _alt.Checked = mods.HasFlag(Mod.Alt);
        _shift.Checked = mods.HasFlag(Mod.Shift);
        _win.Checked = mods.HasFlag(Mod.Win);
        _key.SelectedIndex = template == null ? -1 : KeyChoices.All.ToList().IndexOf(template.Key);

        if (!_tabs.TabPages.Contains(_editTab)) _tabs.TabPages.Add(_editTab);
        _tabs.Invalidate();
        _tabs.SelectedTab = _editTab;
        _name.Focus();
    }

    void CloseEditor(Template? select = null)
    {
        _closingEditor = true;
        try
        {
            _editing = null;
            _tabs.SelectedTab = _listTab;
            if (_tabs.TabPages.Contains(_editTab)) _tabs.TabPages.Remove(_editTab);
        }
        finally
        {
            _closingEditor = false;
        }
        RefreshList(select);
        _list.Focus();
    }

    void SaveEditor()
    {
        if (string.IsNullOrWhiteSpace(_name.Text)) { Warn("Give the template a name.", _name); return; }
        if (string.IsNullOrEmpty(_text.Text)) { Warn("Type the text this template should paste.", _text); return; }
        if (_key.SelectedItem is not KeyItem key) { Warn("Choose the key for the hotkey.", _key); return; }

        var mods = Mod.None;
        if (_ctrl.Checked) mods |= Mod.Ctrl;
        if (_alt.Checked) mods |= Mod.Alt;
        if (_shift.Checked) mods |= Mod.Shift;
        if (_win.Checked) mods |= Mod.Win;
        if (mods == Mod.None && !KeyChoices.IsFunctionKey(key.Key))
        {
            Warn("Tick at least one of Ctrl, Alt, Shift or Win.\nOnly the F-keys can be used alone.", _ctrl);
            return;
        }

        var target = _editing ?? new Template();
        target.Label = _name.Text.Trim();
        target.Text = _text.Text;
        target.Modifiers = mods;
        target.Key = key.Key;
        if (_editing == null) _store.Templates.Add(target);

        Commit(target);
        CloseEditor(target);
    }

    void Warn(string message, Control focus)
    {
        MessageBox.Show(this, message, "Templator", MessageBoxButtons.OK, MessageBoxIcon.Information);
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
            MessageBox.Show(this, "Could not save templates:\n" + ex.Message, "Templator",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        _templatesChanged(); // re-registers hotkeys and calls SetHotkeyStatus
        RefreshList(select);
    }

    sealed record KeyItem(Keys Key)
    {
        public override string ToString() => KeyChoices.Name(Key);
    }
}
