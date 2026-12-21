using System.Runtime.InteropServices;

namespace Templator;

/// <summary>
/// A themed replacement for the key dropdown: a rounded box showing the chosen key with a chevron.
/// Click (or Space, Enter, Down) opens a rounded list of keys. Typing a letter, digit or F-key while
/// it has focus picks that key directly.
/// </summary>
internal sealed class KeyPicker : Control
{
    const int ShadowSize = 3;
    Keys? _selected;
    bool _hover, _open;
    ToolStripDropDown? _popup;

    public event EventHandler? SelectedKeyChanged;

    public KeyPicker()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        TabStop = true;
        Cursor = Cursors.Hand;
        Font = Theme.Ui(10f);
        Size = new Size(150, 38 + ShadowSize);
    }

    public Keys? SelectedKey
    {
        get => _selected;
        set
        {
            if (_selected == value) return;
            _selected = value;
            Invalidate();
            SelectedKeyChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        Focus();
        if (e.Button == MouseButtons.Left) OpenList();
    }

    protected override bool IsInputKey(Keys keyData) =>
        keyData is Keys.Down or Keys.Up or Keys.Enter or Keys.Space || base.IsInputKey(keyData);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Modifiers != Keys.None) return;
        if (e.KeyCode is Keys.Down or Keys.Enter or Keys.Space) { OpenList(); e.Handled = true; return; }
        // Typing a key that can be used picks it straight away.
        if (KeyChoices.All.Contains(e.KeyCode)) { SelectedKey = e.KeyCode; e.Handled = true; e.SuppressKeyPress = true; }
    }

    void OpenList()
    {
        if (_open) return;
        var list = new KeyList(KeyChoices.All, _selected, Width - ShadowSize);
        var host = new ToolStripControlHost(list) { Margin = Padding.Empty, Padding = Padding.Empty, AutoSize = false, Size = list.Size };
        _popup = new ToolStripDropDown { Padding = Padding.Empty, DropShadowEnabled = false, BackColor = Theme.Surface };
        _popup.Items.Add(host);
        using (var path = Theme.Round(new RectangleF(0, 0, list.Width + 1, list.Height + 1), 10))
            _popup.Region = new Region(path);
        list.Picked += key =>
        {
            SelectedKey = key;
            _popup?.Close();
        };
        list.Cancelled += () => _popup?.Close();
        _popup.Closed += (_, _) =>
        {
            _open = false;
            Invalidate();
            BeginInvoke(() => Focus());
        };
        _open = true;
        Invalidate();

        // Open below; flip above if the window has no room below.
        var form = FindForm();
        var below = new Point(0, Height - ShadowSize + 4);
        if (form != null)
        {
            int bottomInWindow = form.PointToClient(PointToScreen(new Point(0, Height + list.Height))).Y;
            if (bottomInWindow > form.ClientSize.Height - 8) below = new Point(0, -list.Height - 4);
        }
        _popup.Show(this, below);
        list.Focus();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Parent?.BackColor ?? Theme.Surface);
        var r = new RectangleF(0.5f, 0.5f, Width - 1.5f - ShadowSize, Height - 1.5f - ShadowSize);
        for (int i = ShadowSize; i >= 1; i--)
            Theme.FillRound(g, Color.FromArgb(Theme.IsDark ? 40 : 14, 0, 0, 0), new RectangleF(r.X + i, r.Y + i, r.Width, r.Height), 10);
        Theme.FillRound(g, _hover && !_open ? Theme.Hover : Theme.Surface, r, 10);
        bool active = Focused || _open;
        Theme.DrawRound(g, active ? Theme.Accent : Theme.FieldBorder, active ? RectangleF.Inflate(r, -0.5f, -0.5f) : r, 10, active ? 2f : 1f);

        var textRect = new Rectangle(12, 0, (int)r.Width - 40, (int)r.Height);
        TextRenderer.DrawText(g, _selected is { } k ? KeyChoices.Name(k) : "Choose key", Font, textRect,
            _selected == null ? Theme.Muted : Theme.Text, TextFormatFlags.VerticalCenter | TextFormatFlags.Left);

        // Chevron.
        float cx = r.Right - 18, cy = r.Height / 2f + (_open ? -1 : 1);
        using var pen = new Pen(Theme.Muted, 1.6f) { StartCap = System.Drawing.Drawing2D.LineCap.Round, EndCap = System.Drawing.Drawing2D.LineCap.Round };
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        if (_open) g.DrawLines(pen, new[] { new PointF(cx - 4, cy + 2), new PointF(cx, cy - 2), new PointF(cx + 4, cy + 2) });
        else g.DrawLines(pen, new[] { new PointF(cx - 4, cy - 2), new PointF(cx, cy + 2), new PointF(cx + 4, cy - 2) });
    }

    /// <summary>The scrolling list inside the pop-up: 7 rows, rounded hover, thin scroll thumb.</summary>
    sealed class KeyList : Control
    {
        const int RowH = 30, VisibleRows = 7, Pad = 4, ThumbW = 4;
        readonly IReadOnlyList<Keys> _keys;
        int _hover, _scroll;
        bool _dragging;
        int _dragStartY, _dragStartScroll;

        public event Action<Keys>? Picked;
        public event Action? Cancelled;

        public KeyList(IReadOnlyList<Keys> keys, Keys? selected, int width)
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.Selectable, true);
            _keys = keys;
            Font = Theme.Ui(10f);
            Size = new Size(Math.Max(width, 120), RowH * VisibleRows + Pad * 2);
            _hover = selected is { } s ? Math.Max(0, IndexOf(s)) : 0;
            _scroll = Math.Clamp(_hover - VisibleRows / 2, 0, MaxScroll);
            Cursor = Cursors.Hand;
        }

        int IndexOf(Keys k) { for (int i = 0; i < _keys.Count; i++) if (_keys[i] == k) return i; return -1; }
        int MaxScroll => Math.Max(0, _keys.Count - VisibleRows);

        Rectangle Row(int i) => new(Pad, Pad + (i - _scroll) * RowH, Width - Pad * 2 - ThumbW - 4, RowH);

        Rectangle Thumb()
        {
            int track = Height - Pad * 2;
            int h = Math.Max(24, track * VisibleRows / _keys.Count);
            int y = Pad + (MaxScroll == 0 ? 0 : (track - h) * _scroll / MaxScroll);
            return new Rectangle(Width - Pad - ThumbW, y, ThumbW, h);
        }

        void HoverTo(int i)
        {
            _hover = Math.Clamp(i, 0, _keys.Count - 1);
            if (_hover < _scroll) _scroll = _hover;
            if (_hover >= _scroll + VisibleRows) _scroll = _hover - VisibleRows + 1;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Theme.Surface);
            for (int i = _scroll; i < Math.Min(_keys.Count, _scroll + VisibleRows); i++)
            {
                var r = Row(i);
                if (i == _hover) Theme.FillRound(g, Theme.AccentLight, new RectangleF(r.X, r.Y + 1, r.Width, r.Height - 2), 7);
                TextRenderer.DrawText(g, KeyChoices.Name(_keys[i]), Font, new Rectangle(r.X + 10, r.Y, r.Width - 10, r.Height),
                    Theme.Text, TextFormatFlags.VerticalCenter | TextFormatFlags.Left);
            }
            Theme.FillRound(g, _dragging ? Theme.Muted : Theme.FieldBorder, Thumb(), 2);
            Theme.DrawRound(g, Theme.FieldBorder, new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), 10);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (_dragging)
            {
                int track = Height - Pad * 2 - Thumb().Height;
                if (track > 0) _scroll = Math.Clamp(_dragStartScroll + (e.Y - _dragStartY) * MaxScroll / track, 0, MaxScroll);
                Invalidate();
                return;
            }
            int i = _scroll + (e.Y - Pad) / RowH;
            if (e.X < Width - Pad - ThumbW - 4 && i >= _scroll && i < Math.Min(_keys.Count, _scroll + VisibleRows) && i != _hover)
            {
                _hover = i;
                Invalidate();
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.X >= Width - Pad - ThumbW - 6)
            {
                _dragging = true;
                _dragStartY = e.Y;
                _dragStartScroll = _scroll;
                Capture = true;
                Invalidate();
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (_dragging) { _dragging = false; Capture = false; Invalidate(); return; }
            int i = _scroll + (e.Y - Pad) / RowH;
            if (i >= 0 && i < _keys.Count && Row(i).Contains(e.Location)) Picked?.Invoke(_keys[i]);
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            _scroll = Math.Clamp(_scroll - Math.Sign(e.Delta) * 2, 0, MaxScroll);
            Invalidate();
        }

        protected override bool IsInputKey(Keys keyData) =>
            keyData is Keys.Up or Keys.Down or Keys.Enter or Keys.Escape or Keys.PageUp or Keys.PageDown || base.IsInputKey(keyData);

        protected override void OnKeyDown(KeyEventArgs e)
        {
            switch (e.KeyCode)
            {
                case Keys.Up: HoverTo(_hover - 1); break;
                case Keys.Down: HoverTo(_hover + 1); break;
                case Keys.PageUp: HoverTo(_hover - VisibleRows); break;
                case Keys.PageDown: HoverTo(_hover + VisibleRows); break;
                case Keys.Enter: Picked?.Invoke(_keys[_hover]); break;
                case Keys.Escape: Cancelled?.Invoke(); break;
                default:
                    int i = IndexOf(e.KeyCode);
                    if (i >= 0) HoverTo(i); // jump to a typed key
                    break;
            }
            e.Handled = true;
        }
    }
}

/// <summary>
/// A thin rounded scroll thumb for a multi-line TextBox that has its own scroll bar turned off,
/// so the box keeps the app's look. Mouse wheel and dragging the thumb both scroll.
/// </summary>
internal sealed class ThinScrollBar : Control
{
    const int EM_GETFIRSTVISIBLELINE = 0xCE, EM_GETLINECOUNT = 0xBA, EM_LINESCROLL = 0xB6;
    [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

    readonly TextBox _box;
    readonly System.Windows.Forms.Timer _poll = new() { Interval = 120 };
    int _first, _total, _visible;
    bool _dragging;
    int _dragStartY, _dragStartFirst;

    public ThinScrollBar(TextBox box)
    {
        _box = box;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw, true);
        Width = 8;
        Dock = DockStyle.Right;
        box.ScrollBars = ScrollBars.None;
        box.MouseWheel += (_, e) =>
        {
            ScrollBy(-Math.Sign(e.Delta) * 3);
            if (e is HandledMouseEventArgs h) h.Handled = true;
        };
        box.TextChanged += (_, _) => Sync();
        box.Resize += (_, _) => Sync();
        _poll.Tick += (_, _) => Sync(); // keeps up with typing, arrow keys and selection drags
        _poll.Start();
        Disposed += (_, _) => _poll.Dispose();
    }

    void Sync()
    {
        if (!_box.IsHandleCreated) return;
        int first = (int)SendMessage(_box.Handle, EM_GETFIRSTVISIBLELINE, IntPtr.Zero, IntPtr.Zero);
        int total = (int)SendMessage(_box.Handle, EM_GETLINECOUNT, IntPtr.Zero, IntPtr.Zero);
        int visible = Math.Max(1, _box.ClientSize.Height / Math.Max(1, _box.Font.Height));
        if (first == _first && total == _total && visible == _visible) return;
        (_first, _total, _visible) = (first, total, visible);
        Invalidate();
    }

    void ScrollBy(int lines)
    {
        if (!_box.IsHandleCreated || lines == 0) return;
        SendMessage(_box.Handle, EM_LINESCROLL, IntPtr.Zero, (IntPtr)lines);
        Sync();
    }

    Rectangle? Thumb()
    {
        if (_total <= _visible) return null;
        int track = Height - 4;
        int h = Math.Max(24, track * _visible / _total);
        int max = _total - _visible;
        int y = 2 + (track - h) * Math.Min(_first, max) / max;
        return new Rectangle(2, y, Width - 4, h);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(Theme.Surface);
        if (Thumb() is { } t) Theme.FillRound(e.Graphics, _dragging ? Theme.Muted : Theme.FieldBorder, t, 2);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (Thumb() is not { } t) return;
        if (t.Contains(e.Location))
        {
            _dragging = true;
            _dragStartY = e.Y;
            _dragStartFirst = _first;
            Capture = true;
        }
        else ScrollBy(e.Y < t.Y ? -_visible : _visible); // click the track to page
        Invalidate();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (!_dragging || Thumb() is not { } t) return;
        int track = Height - 4 - t.Height;
        if (track <= 0) return;
        int target = _dragStartFirst + (e.Y - _dragStartY) * (_total - _visible) / track;
        ScrollBy(target - _first);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        _dragging = false;
        Capture = false;
        Invalidate();
    }
}
