using System.Drawing.Drawing2D;
using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;

namespace SelectTrans;

internal static class UiMetrics
{
    public static float Scale { get; set; } = 1f;

    public static int S(int value) => (int)Math.Round(value * Scale);
}

internal static class UiPaint
{
    public static GraphicsPath RoundRect(Rectangle bounds, int radius)
    {
        int diameter = Math.Max(2, Math.Min(radius * 2, Math.Min(bounds.Width, bounds.Height)));
        var path = new GraphicsPath();
        path.AddArc(bounds.X, bounds.Y, diameter, diameter, 180, 90);
        path.AddArc(bounds.Right - diameter, bounds.Y, diameter, diameter, 270, 90);
        path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
        path.AddArc(bounds.X, bounds.Bottom - diameter, diameter, diameter, 90, 90);
        path.CloseFigure();
        return path;
    }
}

internal sealed class CardPanel : Panel
{
    public CardPanel()
    {
        SetStyle(
            ControlStyles.AllPaintingInWmPaint
            | ControlStyles.OptimizedDoubleBuffer
            | ControlStyles.UserPaint
            | ControlStyles.ResizeRedraw,
            true);
        BackColor = Theme.Bg;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using (var background = new SolidBrush(BackColor))
        {
            e.Graphics.FillRectangle(background, ClientRectangle);
        }

        var rect = new Rectangle(0, 0, Width - 1, Height - 1);
        using GraphicsPath path = UiPaint.RoundRect(rect, UiMetrics.S(14));
        using var fill = new SolidBrush(Theme.Card);
        e.Graphics.FillPath(fill, path);
        using var pen = new Pen(Theme.Border);
        e.Graphics.DrawPath(pen, path);
    }
}

internal sealed class BufferedPanel : Panel
{
    public BufferedPanel()
    {
        DoubleBuffered = true;
    }
}

internal sealed class UiTextInput : Panel
{
    private bool _focused;
    private readonly Label _placeholder;

    public TextBox Box { get; }

    public UiTextInput()
    {
        SetStyle(
            ControlStyles.AllPaintingInWmPaint
            | ControlStyles.OptimizedDoubleBuffer
            | ControlStyles.UserPaint
            | ControlStyles.ResizeRedraw,
            true);
        BackColor = Theme.Card;
        Cursor = Cursors.IBeam;

        Box = new TextBox
        {
            BorderStyle = BorderStyle.None,
            BackColor = Theme.Field,
            ForeColor = Theme.Text,
            Font = Theme.UiFont(9.5f),
            AutoSize = false
        };
        Box.GotFocus += (_, _) =>
        {
            _focused = true;
            UpdatePlaceholder();
            Invalidate();
        };
        Box.LostFocus += (_, _) =>
        {
            _focused = false;
            UpdatePlaceholder();
            Invalidate();
        };
        Box.TextChanged += (_, _) =>
        {
            UpdatePlaceholder();
            OnTextChanged(EventArgs.Empty);
        };
        Controls.Add(Box);

        _placeholder = new Label
        {
            AutoSize = false,
            BackColor = Theme.Field,
            ForeColor = Color.FromArgb(108, 116, 128),
            Font = Box.Font,
            TextAlign = ContentAlignment.MiddleLeft,
            Cursor = Cursors.IBeam,
            UseMnemonic = false
        };
        _placeholder.Click += (_, _) => Box.Focus();
        Controls.Add(_placeholder);
        _placeholder.BringToFront();

        Click += (_, _) => Box.Focus();
        Height = UiMetrics.S(40);
    }

    [AllowNull]
    public override string Text
    {
        get => Box.Text;
        set => Box.Text = value ?? string.Empty;
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string PlaceholderText
    {
        get => _placeholder.Text;
        set
        {
            _placeholder.Text = value;
            UpdatePlaceholder();
        }
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool ReadOnly
    {
        get => Box.ReadOnly;
        set => Box.ReadOnly = value;
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public HorizontalAlignment TextAlign
    {
        get => Box.TextAlign;
        set => Box.TextAlign = value;
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        if (Box is null)
        {
            return;
        }

        int textHeight = Box.PreferredHeight;
        Box.SetBounds(UiMetrics.S(14), (Height - textHeight) / 2, Width - UiMetrics.S(28), textHeight);
        _placeholder.SetBounds(
            UiMetrics.S(14),
            UiMetrics.S(2),
            Math.Max(0, Width - UiMetrics.S(28)),
            Math.Max(0, Height - UiMetrics.S(4)));
    }

    private void UpdatePlaceholder()
    {
        if (_placeholder is null || Box is null)
        {
            return;
        }

        _placeholder.Visible = !Box.Focused && Box.Text.Length == 0 && _placeholder.Text.Length > 0;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using (var background = new SolidBrush(Parent?.BackColor ?? Theme.Card))
        {
            e.Graphics.FillRectangle(background, ClientRectangle);
        }

        var rect = new Rectangle(0, 0, Width - 1, Height - 1);
        using GraphicsPath path = UiPaint.RoundRect(rect, UiMetrics.S(10));
        using var fill = new SolidBrush(Theme.Field);
        e.Graphics.FillPath(fill, path);
        using var pen = new Pen(_focused ? Theme.Accent : Theme.FieldBorder);
        e.Graphics.DrawPath(pen, path);
    }
}

internal sealed class UiSelect : Control
{
    private readonly List<(string Text, string Value)> _items = new();
    private int _selectedIndex = -1;
    private bool _focused;

    public event EventHandler? SelectedIndexChanged;

    public UiSelect()
    {
        SetStyle(
            ControlStyles.AllPaintingInWmPaint
            | ControlStyles.OptimizedDoubleBuffer
            | ControlStyles.UserPaint
            | ControlStyles.ResizeRedraw
            | ControlStyles.Selectable,
            true);
        BackColor = Theme.Card;
        ForeColor = Theme.Text;
        Font = Theme.UiFont(9.5f);
        Height = UiMetrics.S(40);
        TabStop = true;
        Cursor = Cursors.Hand;
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int SelectedIndex
    {
        get => _selectedIndex;
        set
        {
            if (value < -1 || value >= _items.Count || value == _selectedIndex)
            {
                return;
            }

            _selectedIndex = value;
            Invalidate();
            SelectedIndexChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public string? SelectedValue => _selectedIndex >= 0 ? _items[_selectedIndex].Value : null;

    public void SetItems(IEnumerable<(string Text, string Value)> items, string? selectedValue)
    {
        _items.Clear();
        _items.AddRange(items);
        int index = selectedValue is null ? -1 : _items.FindIndex(x => x.Value == selectedValue);
        _selectedIndex = index >= 0 ? index : (_items.Count > 0 ? 0 : -1);
        Invalidate();
    }

    protected override void OnClick(EventArgs e)
    {
        base.OnClick(e);
        Focus();
        ShowMenu();
    }

    protected override void OnGotFocus(EventArgs e)
    {
        base.OnGotFocus(e);
        _focused = true;
        Invalidate();
    }

    protected override void OnLostFocus(EventArgs e)
    {
        base.OnLostFocus(e);
        _focused = false;
        Invalidate();
    }

    protected override bool IsInputKey(Keys keyData)
        => keyData is Keys.Up or Keys.Down or Keys.Space or Keys.Enter || base.IsInputKey(keyData);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode is Keys.Enter or Keys.Space)
        {
            ShowMenu();
            e.Handled = true;
        }
        else if (e.KeyCode == Keys.Down)
        {
            SelectedIndex = Math.Min(_items.Count - 1, _selectedIndex + 1);
            e.Handled = true;
        }
        else if (e.KeyCode == Keys.Up)
        {
            SelectedIndex = Math.Max(0, _selectedIndex - 1);
            e.Handled = true;
        }

        base.OnKeyDown(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using (var background = new SolidBrush(Parent?.BackColor ?? Theme.Card))
        {
            e.Graphics.FillRectangle(background, ClientRectangle);
        }

        var rect = new Rectangle(0, 0, Width - 1, Height - 1);
        using GraphicsPath path = UiPaint.RoundRect(rect, UiMetrics.S(10));
        using var fill = new SolidBrush(Theme.Field);
        e.Graphics.FillPath(fill, path);
        using var pen = new Pen(_focused ? Theme.Accent : Theme.FieldBorder);
        e.Graphics.DrawPath(pen, path);

        string text = _selectedIndex >= 0 ? _items[_selectedIndex].Text : "";
        var textRect = new Rectangle(UiMetrics.S(14), 0, Width - UiMetrics.S(46), Height);
        TextRenderer.DrawText(
            e.Graphics,
            text,
            Font,
            textRect,
            Theme.Text,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

        int cx = Width - UiMetrics.S(20);
        int cy = Height / 2;
        using var chevron = new Pen(Theme.Muted, Math.Max(1.4f, UiMetrics.S(2) * 0.8f));
        e.Graphics.DrawLines(chevron, new[]
        {
            new Point(cx - UiMetrics.S(5), cy - UiMetrics.S(2)),
            new Point(cx, cy + UiMetrics.S(3)),
            new Point(cx + UiMetrics.S(5), cy - UiMetrics.S(2))
        });
    }

    private void ShowMenu()
    {
        if (_items.Count == 0)
        {
            return;
        }

        int itemHeight = UiMetrics.S(34);
        var menu = new ContextMenuStrip
        {
            AutoSize = false,
            Size = new Size(Width, itemHeight * _items.Count + UiMetrics.S(8)),
            BackColor = Theme.Card,
            ForeColor = Theme.Text,
            Font = Font,
            ShowImageMargin = false,
            Padding = new Padding(UiMetrics.S(4)),
            Renderer = new DarkMenuRenderer()
        };
        menu.Closed += (_, _) =>
        {
            if (IsDisposed || !IsHandleCreated)
            {
                menu.Dispose();
                return;
            }

            BeginInvoke((Action)menu.Dispose);
        };

        for (int i = 0; i < _items.Count; i++)
        {
            int index = i;
            string prefix = index == _selectedIndex ? "✓  " : "   ";
            var item = new ToolStripMenuItem(prefix + _items[i].Text)
            {
                AutoSize = false,
                Size = new Size(Width - UiMetrics.S(10), itemHeight),
                ForeColor = index == _selectedIndex ? Theme.Accent : Theme.Text,
                Padding = new Padding(UiMetrics.S(10), 0, 0, 0),
                TextAlign = ContentAlignment.MiddleLeft
            };
            item.Click += (_, _) => SelectedIndex = index;
            menu.Items.Add(item);
        }

        menu.Show(this, new Point(0, Height + UiMetrics.S(4)));
    }

    private sealed class DarkMenuRenderer : ToolStripProfessionalRenderer
    {
        private sealed class DarkColors : ProfessionalColorTable
        {
            public override Color ToolStripDropDownBackground => Theme.Card;
            public override Color ImageMarginGradientBegin => Theme.Card;
            public override Color ImageMarginGradientMiddle => Theme.Card;
            public override Color ImageMarginGradientEnd => Theme.Card;
            public override Color MenuBorder => Theme.Border;
            public override Color MenuItemSelected => Theme.FieldBorder;
            public override Color MenuItemBorder => Color.Transparent;
            public override Color SeparatorDark => Theme.Border;
            public override Color SeparatorLight => Theme.Border;
        }

        public DarkMenuRenderer() : base(new DarkColors())
        {
            RoundedEdges = false;
        }

        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
            => e.Graphics.Clear(Theme.Card);

        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            using var pen = new Pen(Theme.Border);
            e.Graphics.DrawRectangle(pen, 0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1);
        }

        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            if (!e.Item.Selected)
            {
                return;
            }

            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var rect = new Rectangle(4, 2, e.Item.Width - 8, e.Item.Height - 4);
            using GraphicsPath path = UiPaint.RoundRect(rect, 6);
            using var brush = new SolidBrush(Theme.FieldBorder);
            e.Graphics.FillPath(brush, path);
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = e.Item.Selected ? Theme.Text : e.Item.ForeColor;
            base.OnRenderItemText(e);
        }
    }
}

internal sealed class UiSwitch : CheckBox
{
    public UiSwitch()
    {
        SetStyle(
            ControlStyles.AllPaintingInWmPaint
            | ControlStyles.OptimizedDoubleBuffer
            | ControlStyles.UserPaint
            | ControlStyles.ResizeRedraw,
            true);
        AutoSize = false;
        Size = new Size(UiMetrics.S(42), UiMetrics.S(24));
        BackColor = Theme.Card;
        Cursor = Cursors.Hand;
        TabStop = false;
    }

    protected override void OnCheckedChanged(EventArgs e)
    {
        base.OnCheckedChanged(e);
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using (var background = new SolidBrush(Parent?.BackColor ?? Theme.Card))
        {
            e.Graphics.FillRectangle(background, ClientRectangle);
        }

        int height = Height - UiMetrics.S(4);
        int width = Width - UiMetrics.S(2);
        int top = UiMetrics.S(2);
        int knob = height - UiMetrics.S(6);

        var trackRect = new Rectangle(UiMetrics.S(1), top, width, height);
        using (GraphicsPath track = UiPaint.RoundRect(trackRect, height / 2))
        using (var brush = new SolidBrush(Checked ? Theme.Accent : Theme.SwitchOff))
        {
            e.Graphics.FillPath(brush, track);
        }

        int knobX = Checked
            ? trackRect.Right - knob - UiMetrics.S(3)
            : trackRect.Left + UiMetrics.S(3);
        using (var brush = new SolidBrush(Checked ? Color.White : Theme.Muted))
        {
            e.Graphics.FillEllipse(brush, knobX, top + UiMetrics.S(3), knob, knob);
        }
    }
}

internal sealed class UiHotkeyBox : Panel
{
    private readonly Label _value;
    private bool _focused;

    public event KeyEventHandler? HotkeyKeyDown;

    public UiHotkeyBox()
    {
        SetStyle(
            ControlStyles.AllPaintingInWmPaint
            | ControlStyles.OptimizedDoubleBuffer
            | ControlStyles.UserPaint
            | ControlStyles.ResizeRedraw
            | ControlStyles.Selectable,
            true);
        BackColor = Theme.Card;
        TabStop = true;
        Cursor = Cursors.Hand;

        _value = new Label
        {
            AutoSize = false,
            BackColor = Theme.Field,
            ForeColor = Theme.Text,
            Font = Theme.UiFont(10f, FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleCenter,
            Cursor = Cursors.Hand
        };
        _value.Click += (_, _) => Focus();
        Controls.Add(_value);
        Click += (_, _) => Focus();
        Height = UiMetrics.S(40);
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string Value
    {
        get => _value.Text;
        set => _value.Text = value;
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        if (_value is null)
        {
            return;
        }

        _value.SetBounds(
            UiMetrics.S(14),
            UiMetrics.S(2),
            Math.Max(0, Width - UiMetrics.S(28)),
            Math.Max(0, Height - UiMetrics.S(4)));
    }

    protected override void OnGotFocus(EventArgs e)
    {
        base.OnGotFocus(e);
        _focused = true;
        Invalidate();
    }

    protected override void OnLostFocus(EventArgs e)
    {
        base.OnLostFocus(e);
        _focused = false;
        Invalidate();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        HotkeyKeyDown?.Invoke(this, e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using (var background = new SolidBrush(Parent?.BackColor ?? Theme.Card))
        {
            e.Graphics.FillRectangle(background, ClientRectangle);
        }

        var rect = new Rectangle(0, 0, Width - 1, Height - 1);
        using GraphicsPath path = UiPaint.RoundRect(rect, UiMetrics.S(10));
        using var fill = new SolidBrush(Theme.Field);
        e.Graphics.FillPath(fill, path);
        using var pen = new Pen(_focused ? Theme.Accent : Theme.FieldBorder);
        e.Graphics.DrawPath(pen, path);
    }
}

internal enum UiButtonKind
{
    Accent,
    Ghost
}

internal sealed class UiButton : Button
{
    private bool _hover;
    private bool _down;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public UiButtonKind Kind { get; set; } = UiButtonKind.Ghost;

    public UiButton()
    {
        SetStyle(
            ControlStyles.AllPaintingInWmPaint
            | ControlStyles.OptimizedDoubleBuffer
            | ControlStyles.UserPaint
            | ControlStyles.ResizeRedraw,
            true);
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        Font = Theme.UiFont(9.5f, FontStyle.Bold);
        Height = UiMetrics.S(38);
        Cursor = Cursors.Hand;
        TabStop = true;
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        _hover = true;
        Invalidate();
        base.OnMouseEnter(e);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        _hover = false;
        _down = false;
        Invalidate();
        base.OnMouseLeave(e);
    }

    protected override void OnMouseDown(MouseEventArgs mevent)
    {
        _down = true;
        Invalidate();
        base.OnMouseDown(mevent);
    }

    protected override void OnMouseUp(MouseEventArgs mevent)
    {
        _down = false;
        Invalidate();
        base.OnMouseUp(mevent);
    }

    protected override void OnPaint(PaintEventArgs pevent)
    {
        pevent.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using (var background = new SolidBrush(Parent?.BackColor ?? Theme.Bg))
        {
            pevent.Graphics.FillRectangle(background, ClientRectangle);
        }

        var rect = new Rectangle(0, 0, Width - 1, Height - 1);
        Color back;
        Color fore;
        Color? border = null;

        if (Kind == UiButtonKind.Accent)
        {
            back = !Enabled
                ? Theme.Border
                : _down
                    ? Color.FromArgb(62, 112, 198)
                    : _hover
                        ? Theme.AccentHover
                        : Theme.Accent;
            fore = Enabled ? Color.White : Theme.Muted;
        }
        else
        {
            back = !Enabled
                ? Theme.Card
                : _down
                    ? Theme.ButtonDown
                    : _hover
                        ? Theme.ButtonHover
                        : Theme.Card;
            fore = Enabled ? Theme.Text : Theme.Muted;
            border = Theme.FieldBorder;
        }

        using (GraphicsPath path = UiPaint.RoundRect(rect, UiMetrics.S(10)))
        using (var brush = new SolidBrush(back))
        {
            pevent.Graphics.FillPath(brush, path);
            if (border is Color borderColor)
            {
                using var pen = new Pen(borderColor);
                pevent.Graphics.DrawPath(pen, path);
            }
        }

        TextRenderer.DrawText(
            pevent.Graphics,
            Text,
            Font,
            rect,
            fore,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
    }
}

internal sealed class UiField : Panel
{
    private readonly Label _caption;

    public UiTextInput Input { get; }

    public UiField(string caption, string placeholder, string text)
    {
        BackColor = Theme.Card;

        _caption = new Label
        {
            Text = caption,
            AutoSize = false,
            BackColor = Theme.Card,
            ForeColor = Theme.Muted,
            Font = Theme.UiFont(8.75f)
        };
        _caption.SetBounds(0, 0, Width, UiMetrics.S(18));

        Input = new UiTextInput
        {
            Text = text,
            PlaceholderText = placeholder
        };
        Input.SetBounds(0, UiMetrics.S(22), Width, UiMetrics.S(40));

        Controls.Add(_caption);
        Controls.Add(Input);
        Height = UiMetrics.S(64);
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string Value
    {
        get => Input.Text.Trim();
        set => Input.Text = value;
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        if (_caption is null || Input is null)
        {
            return;
        }

        _caption.SetBounds(0, 0, Width, UiMetrics.S(18));
        Input.SetBounds(0, UiMetrics.S(22), Width, UiMetrics.S(40));
    }
}
