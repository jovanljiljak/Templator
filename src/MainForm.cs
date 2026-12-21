namespace Templator;

/// <summary>The window for adding, editing and deleting templates.</summary>
internal sealed class MainForm : Form
{
    readonly TemplateStore _store;
    readonly Action _templatesChanged;
    HashSet<HotkeyCombo> _failed = new();
    bool _paused;

    readonly ListView _list = new()
    {
        Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, MultiSelect = false,
        HideSelection = false, GridLines = true, ShowItemToolTips = true,
    };
    readonly TextBox _text = new()
    {
        Dock = DockStyle.Fill, Multiline = true, AcceptsReturn = true, AcceptsTab = true,
        ScrollBars = ScrollBars.Vertical, Height = 130, MaxLength = 0,
    };
    readonly TextBox _label = new() { Dock = DockStyle.Fill };
    readonly CheckBox _ctrl = new() { Text = "Ctrl", AutoSize = true };
    readonly CheckBox _alt = new() { Text = "Alt", AutoSize = true };
    readonly CheckBox _shift = new() { Text = "Shift", AutoSize = true };
    readonly CheckBox _win = new() { Text = "Win", AutoSize = true };
    readonly ComboBox _key = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 110 };
    readonly Button _new = new() { Text = "New", AutoSize = true };
    readonly Button _add = new() { Text = "Add", AutoSize = true };
    readonly Button _replace = new() { Text = "Replace", AutoSize = true };
    readonly Button _delete = new() { Text = "Delete", AutoSize = true };
    readonly Button _up = new() { Text = "Move up", AutoSize = true };
    readonly Button _down = new() { Text = "Move down", AutoSize = true };
    readonly CheckBox _startup = new() { Text = "Start with Windows", AutoSize = true };
    readonly Label _status = new() { AutoSize = true, Padding = new Padding(12, 4, 0, 0) };

    public MainForm(TemplateStore store, Icon icon, Action templatesChanged)
    {
        _store = store;
        _templatesChanged = templatesChanged;
        Text = "Templator";
        Icon = icon;
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(620, 520);
        Size = new Size(820, 640);
        Font = SystemFonts.MessageBoxFont ?? Font;

        _list.Columns.Add("Hotkey", 130);
        _list.Columns.Add("Menu text", 180);
        _list.Columns.Add("Template text", 440);
        _list.SelectedIndexChanged += (_, _) => LoadSelection();

        foreach (var k in KeyChoices.All) _key.Items.Add(new KeyItem(k));

        var hotkeyRow = Flow(_ctrl, _alt, _shift, _win, new Label { Text = "+", AutoSize = true, Padding = new Padding(0, 4, 4, 0) }, _key);
        var buttonRow = Flow(_new, _add, _replace, _delete, new Label { Width = 24 }, _up, _down);

        var editor = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, AutoSize = true, Padding = new Padding(0, 8, 0, 0) };
        editor.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        editor.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        AddRow(editor, "Template text", _text);
        AddRow(editor, "Menu text", _label);
        AddRow(editor, "Hotkey", hotkeyRow);
        AddRow(editor, "", buttonRow);

        var footer = Flow(_startup, _status);

        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, Padding = new Padding(10) };
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.Controls.Add(_list, 0, 0);
        root.Controls.Add(editor, 0, 1);
        root.Controls.Add(footer, 0, 2);
        Controls.Add(root);

        var tips = new ToolTip();
        tips.SetToolTip(_label, "Shown in the pop-up list when several templates share the same hotkey.");
        tips.SetToolTip(_replace, "Save your changes over the selected template.");
        tips.SetToolTip(_up, "Order of templates in the pop-up list.");

        _new.Click += (_, _) => ClearEditor();
        _add.Click += (_, _) => AddTemplate();
        _replace.Click += (_, _) => ReplaceTemplate();
        _delete.Click += (_, _) => DeleteTemplate();
        _up.Click += (_, _) => MoveSelected(-1);
        _down.Click += (_, _) => MoveSelected(+1);
        _list.KeyDown += (_, e) => { if (e.KeyCode == Keys.Delete) DeleteTemplate(); };

        _startup.Checked = Startup.IsEnabled;
        _startup.CheckedChanged += (_, _) => Startup.SetEnabled(_startup.Checked);

        RefreshList();
        ClearEditor();
    }

    public void SyncStartupCheckbox() => _startup.Checked = Startup.IsEnabled;

    /// <summary>Shows which hotkeys Windows refused and whether hotkeys are paused.</summary>
    public void SetHotkeyStatus(HashSet<HotkeyCombo> failed, bool paused)
    {
        _failed = failed;
        _paused = paused;
        RefreshList();
    }

    static FlowLayoutPanel Flow(params Control[] controls)
    {
        var p = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Dock = DockStyle.Fill, Margin = new Padding(0) };
        p.Controls.AddRange(controls);
        return p;
    }

    static void AddRow(TableLayoutPanel t, string caption, Control field)
    {
        int row = t.RowCount++;
        t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        t.Controls.Add(new Label { Text = caption, AutoSize = true, Padding = new Padding(0, 6, 8, 0) }, 0, row);
        t.Controls.Add(field, 1, row);
    }

    Template? Selected =>
        _list.SelectedIndices.Count == 1 ? _store.Templates[_list.SelectedIndices[0]] : null;

    void RefreshList(int? select = null)
    {
        int keep = select ?? (_list.SelectedIndices.Count == 1 ? _list.SelectedIndices[0] : -1);
        _list.BeginUpdate();
        _list.Items.Clear();
        foreach (var t in _store.Templates)
        {
            var preview = t.Text.Replace("\r\n", " ⏎ ").Replace("\n", " ⏎ ");
            var item = new ListViewItem(new[] { t.Combo.ToString(), t.Label, preview });
            if (_failed.Contains(t.Combo))
            {
                item.ForeColor = Color.Firebrick;
                item.ToolTipText = "This hotkey is already used by Windows or another app.";
            }
            _list.Items.Add(item);
        }
        if (keep >= 0 && keep < _list.Items.Count)
        {
            _list.Items[keep].Selected = true;
            _list.Items[keep].EnsureVisible();
        }
        _list.EndUpdate();

        int shared = _store.Templates.GroupBy(t => t.Combo).Count(g => g.Count() > 1);
        _status.ForeColor = SystemColors.ControlText;
        if (_paused)
            _status.Text = "Hotkeys are paused (tray menu).";
        else if (_failed.Count > 0)
        {
            _status.ForeColor = Color.Firebrick;
            _status.Text = "Not available, already in use: " + string.Join(", ", _failed) + ". Pick another key.";
        }
        else
            _status.Text = $"{_store.Templates.Count} templates" + (shared > 0 ? $", {shared} hotkeys show a pick list" : "") + ".";
    }

    void LoadSelection()
    {
        var t = Selected;
        bool has = t != null;
        _replace.Enabled = _delete.Enabled = _up.Enabled = _down.Enabled = has;
        if (t == null) return;
        _text.Text = t.Text.Replace("\r\n", "\n").Replace("\n", "\r\n");
        _label.Text = t.Label;
        _ctrl.Checked = t.Modifiers.HasFlag(Mod.Ctrl);
        _alt.Checked = t.Modifiers.HasFlag(Mod.Alt);
        _shift.Checked = t.Modifiers.HasFlag(Mod.Shift);
        _win.Checked = t.Modifiers.HasFlag(Mod.Win);
        _key.SelectedIndex = KeyChoices.All.ToList().IndexOf(t.Key);
    }

    void ClearEditor()
    {
        _list.SelectedIndices.Clear();
        _text.Clear();
        _label.Clear();
        _ctrl.Checked = true;
        _alt.Checked = _shift.Checked = _win.Checked = false;
        _key.SelectedIndex = -1;
        _replace.Enabled = _delete.Enabled = _up.Enabled = _down.Enabled = false;
        _text.Focus();
    }

    /// <summary>Builds a template from the editor, or explains what is missing.</summary>
    Template? ReadEditor()
    {
        if (string.IsNullOrEmpty(_text.Text))
            return Warn("Type the text this template should paste.", _text);
        if (_key.SelectedItem is not KeyItem key)
            return Warn("Choose the key for the hotkey.", _key);

        var mods = Mod.None;
        if (_ctrl.Checked) mods |= Mod.Ctrl;
        if (_alt.Checked) mods |= Mod.Alt;
        if (_shift.Checked) mods |= Mod.Shift;
        if (_win.Checked) mods |= Mod.Win;

        if (mods == Mod.None && !KeyChoices.IsFunctionKey(key.Key))
            return Warn("Tick at least one of Ctrl, Alt, Shift or Win.\nOnly the F-keys can be used alone.", _ctrl);

        return new Template { Text = _text.Text, Label = _label.Text.Trim(), Modifiers = mods, Key = key.Key };
    }

    Template? Warn(string message, Control focus)
    {
        MessageBox.Show(this, message, "Templator", MessageBoxButtons.OK, MessageBoxIcon.Information);
        focus.Focus();
        return null;
    }

    void AddTemplate()
    {
        if (ReadEditor() is not { } t) return;
        _store.Templates.Add(t);
        Commit(_store.Templates.Count - 1);
    }

    void ReplaceTemplate()
    {
        if (_list.SelectedIndices.Count != 1) return;
        if (ReadEditor() is not { } t) return;
        int i = _list.SelectedIndices[0];
        _store.Templates[i] = t;
        Commit(i);
    }

    void DeleteTemplate()
    {
        if (Selected is not { } t) return;
        var answer = MessageBox.Show(this, $"Delete \"{t.DisplayName}\" ({t.Combo})?", "Templator",
            MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2);
        if (answer != DialogResult.Yes) return;
        _store.Templates.Remove(t);
        Commit(null);
        ClearEditor();
    }

    void MoveSelected(int delta)
    {
        if (_list.SelectedIndices.Count != 1) return;
        int i = _list.SelectedIndices[0], j = i + delta;
        if (j < 0 || j >= _store.Templates.Count) return;
        (_store.Templates[i], _store.Templates[j]) = (_store.Templates[j], _store.Templates[i]);
        Commit(j);
    }

    void Commit(int? select)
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
        _list.SelectedIndices.Clear();
        RefreshList(select);
    }

    sealed record KeyItem(Keys Key)
    {
        public override string ToString() => KeyChoices.Name(Key);
    }
}
