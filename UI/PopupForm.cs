using System.Drawing.Drawing2D;

namespace SelectTrans;

internal sealed class PopupForm : Form
{
    private const int WS_EX_TOOLWINDOW = 0x00000080;
    private const int WS_EX_NOACTIVATE = 0x08000000;

    private enum PopupState
    {
        Loading,
        Result,
        Error,
        Hint
    }

    private readonly TextBox _sourceBox;
    private readonly TextBox _translation;
    private readonly Button _copyButton;
    private readonly Button _settingsButton;
    private readonly System.Windows.Forms.Timer _hintTimer = new();
    private readonly System.Windows.Forms.Timer _copyTimer = new();
    private readonly System.Windows.Forms.Timer _scrollSyncTimer = new();
    private readonly GlobalHooks _hooks = new();
    private readonly Font _metaFont = new("Microsoft YaHei UI", 8.5f);
    private readonly Font _sourceFont = new("Microsoft YaHei UI", 9.5f);

    private AppSettings _settings;
    private PopupTheme _popupTheme;
    private PopupState _state = PopupState.Loading;
    private string _meta = "";
    private string _source = "";
    private string _translationText = "";
    private Rectangle _anchor = new(200, 200, 1, 1);
    private Rectangle _headerRect;
    private Rectangle _footerHintRect;
    private int _dividerX;
    private int _pad;
    private float _scale = 1f;
    private int _shownTick;
    private bool _dragging;
    private Point _dragStart;
    private Point _dragOrigin;
    private bool _syncingScroll;
    private int _lastSourceLine = -1;
    private int _lastTranslationLine = -1;

    public event Action? SettingsRequested;

    public event Action? Hidden;

    public PopupForm(AppSettings settings)
    {
        _settings = settings;
        _popupTheme = Theme.GetPopupTheme(settings.PopupThemeId);

        SetStyle(
            ControlStyles.OptimizedDoubleBuffer
            | ControlStyles.AllPaintingInWmPaint
            | ControlStyles.UserPaint,
            true);

        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.Manual;
        AutoScaleMode = AutoScaleMode.None;
        BackColor = _popupTheme.Background;
        Font = new Font("Microsoft YaHei UI", 9.5f);
        Size = new Size(420, 160);
        _ = Handle;

        _translation = new TextBox
        {
            Multiline = true,
            ReadOnly = true,
            BorderStyle = BorderStyle.None,
            BackColor = _popupTheme.Background,
            ForeColor = _popupTheme.Text,
            Font = new Font("Microsoft YaHei UI", 10f),
            ScrollBars = ScrollBars.Vertical,
            WordWrap = true,
            TabStop = false,
            ShortcutsEnabled = true
        };

        _sourceBox = new TextBox
        {
            Multiline = true,
            ReadOnly = true,
            BorderStyle = BorderStyle.None,
            BackColor = _popupTheme.Background,
            ForeColor = _popupTheme.SourceText,
            Font = _sourceFont,
            ScrollBars = ScrollBars.Vertical,
            WordWrap = true,
            TabStop = false,
            ShortcutsEnabled = true,
            Visible = false
        };

        _copyButton = CreateButton("复制译文");
        _settingsButton = CreateButton("设置");
        _copyButton.Enabled = false;
        _copyButton.Click += (_, _) => CopyTranslation();
        _settingsButton.Click += (_, _) =>
        {
            Log.Info("关闭弹窗：打开设置");
            HidePopup();
            SettingsRequested?.Invoke();
        };

        Controls.Add(_sourceBox);
        Controls.Add(_translation);
        Controls.Add(_copyButton);
        Controls.Add(_settingsButton);

        _hooks.EscapePressed += () =>
        {
            Log.Info("关闭弹窗：Esc");
            HidePopup();
        };
        _hooks.MouseDownScreen += OnGlobalMouseDown;

        _hintTimer.Tick += (_, _) =>
        {
            _hintTimer.Stop();
            HidePopup();
        };

        _copyTimer.Interval = 1200;
        _copyTimer.Tick += (_, _) =>
        {
            _copyTimer.Stop();
            _copyButton.Text = "复制译文";
        };

        _scrollSyncTimer.Interval = 35;
        _scrollSyncTimer.Tick += (_, _) => SyncScrollPositions();
    }

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            CreateParams parameters = base.CreateParams;
            parameters.ExStyle |= WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE;
            return parameters;
        }
    }

    public void ApplySettings(AppSettings settings)
    {
        _settings = settings;
        _popupTheme = Theme.GetPopupTheme(settings.PopupThemeId);
        ApplyThemeColors();
        if (Visible)
        {
            ApplyLayout();
        }
    }

    private void ApplyThemeColors()
    {
        BackColor = _popupTheme.Background;
        _translation.BackColor = _popupTheme.Background;
        _translation.ForeColor = _state switch
        {
            PopupState.Error => _popupTheme.Error,
            PopupState.Result => _popupTheme.Text,
            _ => _popupTheme.Muted
        };
        _sourceBox.BackColor = _popupTheme.Background;
        _sourceBox.ForeColor = _popupTheme.SourceText;
        StyleButton(_copyButton);
        StyleButton(_settingsButton);
        Invalidate(true);
    }

    public void ShowLoading(Rectangle anchor, string meta)
    {
        _anchor = anchor;
        _meta = meta;
        _source = "";
        _sourceBox.Text = "";
        _sourceBox.Visible = false;
        _state = PopupState.Loading;
        _translationText = "";
        _translation.Text = "翻译中…";
        _translation.ForeColor = _popupTheme.Muted;
        _copyButton.Enabled = false;
        _hintTimer.Stop();
        ApplyLayout();
        ShowPopup();
    }

    public void SetSource(string text, string meta)
    {
        _source = ForDisplay(text);
        _sourceBox.Text = _source;
        _meta = meta;
        ApplyLayout();
    }

    public void ShowResult(string text, string meta)
    {
        _state = PopupState.Result;
        _meta = meta;
        _translationText = ForDisplay(text);
        _translation.Text = _translationText;
        _translation.ForeColor = _popupTheme.Text;
        _copyButton.Enabled = true;
        _hintTimer.Stop();
        ApplyLayout();
    }

    public void ShowError(string message, string meta)
    {
        _state = PopupState.Error;
        _meta = meta;
        _translationText = "";
        _translation.Text = ForDisplay(message);
        _translation.ForeColor = _popupTheme.Error;
        _copyButton.Enabled = false;
        _hintTimer.Stop();
        ApplyLayout();
    }

    public void ShowHint(string title, string message, Rectangle anchor)
    {
        _anchor = anchor;
        _meta = title;
        _source = "";
        _sourceBox.Text = "";
        _sourceBox.Visible = false;
        _state = PopupState.Hint;
        _translationText = "";
        _translation.Text = ForDisplay(message);
        _translation.ForeColor = _popupTheme.Muted;
        _copyButton.Enabled = false;
        ApplyLayout();
        ShowPopup();
        _hintTimer.Interval = 3600;
        _hintTimer.Start();
    }

    public void HidePopup()
    {
        _hintTimer.Stop();
        _scrollSyncTimer.Stop();
        _hooks.Uninstall();
        _dragging = false;
        bool wasVisible = Visible;
        if (wasVisible)
        {
            Hide();
        }

        Hidden?.Invoke();
    }

    private Button CreateButton(string text)
    {
        var button = new Button
        {
            Text = text,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Microsoft YaHei UI", 8.75f),
            Cursor = Cursors.Hand,
            TabStop = false,
            UseVisualStyleBackColor = false
        };
        StyleButton(button);
        return button;
    }

    private void StyleButton(Button button)
    {
        button.BackColor = _popupTheme.ButtonBack;
        button.ForeColor = _popupTheme.Text;
        button.FlatAppearance.BorderColor = _popupTheme.Border;
        button.FlatAppearance.MouseOverBackColor = _popupTheme.ButtonHover;
        button.FlatAppearance.MouseDownBackColor = _popupTheme.ButtonDown;
    }

    private void ShowPopup()
    {
        _shownTick = Environment.TickCount;
        if (!Visible)
        {
            Show();
        }

        NativeMethods.SetWindowPos(
            Handle,
            NativeMethods.HWND_TOPMOST,
            Left,
            Top,
            Width,
            Height,
            NativeMethods.SWP_NOACTIVATE | NativeMethods.SWP_SHOWWINDOW);

        _hooks.Install();
        UpdateScrollSyncTimer();
    }

    private void ApplyLayout()
    {
        if (!IsHandleCreated)
        {
            _ = Handle;
        }

        _scale = DeviceDpi / 96f;
        int S(int value) => (int)Math.Round(value * _scale);

        _pad = S(15);
        Rectangle working = Screen.FromPoint(new Point(_anchor.X, _anchor.Y)).WorkingArea;
        bool showSource = _settings.ShowSource
            && _state != PopupState.Hint
            && !string.IsNullOrWhiteSpace(_source);
        int width = Math.Min(showSource ? S(700) : S(420), Math.Max(S(280), working.Width - S(16)));
        int innerWidth = Math.Max(S(1), width - _pad * 2);
        int headerHeight = S(18);
        _headerRect = new Rectangle(_pad + S(12), _pad, innerWidth - S(12), headerHeight);

        int contentTop = _pad + headerHeight + S(8);
        int splitGap = showSource ? S(28) : 0;
        int sourceWidth = showSource ? (innerWidth - splitGap) / 2 : 0;
        int translationWidth = showSource ? innerWidth - splitGap - sourceWidth : innerWidth;
        int translationLeft = showSource ? _pad + sourceWidth + splitGap : _pad;

        int sourceMeasured = showSource
            ? MeasureHeight(_sourceBox.Text, _sourceBox.Font, Math.Max(1, sourceWidth - S(2)))
            : 0;
        int translationMeasured = MeasureHeight(
            _translation.Text,
            _translation.Font,
            Math.Max(1, translationWidth - S(2)));
        int lineHeight = Math.Max(_sourceBox.Font.Height, _translation.Font.Height);
        int footerHeight = S(40);
        int availableContentHeight = Math.Max(
            lineHeight + S(4),
            working.Height - contentTop - footerHeight - S(16));
        int maxContentHeight = Math.Min(showSource ? S(380) : S(250), availableContentHeight);
        int contentHeight = Math.Max(
            lineHeight + S(4),
            Math.Min(Math.Max(sourceMeasured, translationMeasured) + S(6), maxContentHeight));

        SetScrollBars(_translation, translationMeasured + S(6) > contentHeight);
        if (showSource)
        {
            SetScrollBars(_sourceBox, sourceMeasured + S(6) > contentHeight);
            _sourceBox.SetBounds(_pad, contentTop, sourceWidth, contentHeight);
        }
        else
        {
            _sourceBox.SetBounds(0, 0, 0, 0);
        }

        _sourceBox.Visible = showSource;
        _translation.SetBounds(translationLeft, contentTop, translationWidth, contentHeight);
        _dividerX = showSource ? _pad + sourceWidth + splitGap / 2 : 0;
        int height = contentTop + contentHeight + S(8) + footerHeight;

        Width = width;
        Height = height;

        int buttonWidth = S(72);
        int buttonHeight = S(26);
        int buttonY = height - footerHeight + S(6);
        _settingsButton.SetBounds(width - _pad - buttonWidth, buttonY, buttonWidth, buttonHeight);
        _copyButton.SetBounds(
            width - _pad - buttonWidth * 2 - S(8),
            buttonY,
            buttonWidth,
            buttonHeight);
        _footerHintRect = new Rectangle(
            _pad,
            buttonY,
            Math.Max(0, innerWidth - buttonWidth * 2 - S(16)),
            buttonHeight);

        PositionNearAnchor();

        if (Visible)
        {
            NativeMethods.SetWindowPos(
                Handle,
                NativeMethods.HWND_TOPMOST,
                Left,
                Top,
                Width,
                Height,
                NativeMethods.SWP_NOACTIVATE);
        }

        Invalidate(true);
        UpdateScrollSyncTimer();
    }

    private static void SetScrollBars(TextBox box, bool needed)
    {
        ScrollBars desired = needed ? ScrollBars.Vertical : ScrollBars.None;
        if (box.ScrollBars != desired)
        {
            box.ScrollBars = desired;
        }
    }

    private void UpdateScrollSyncTimer()
    {
        _lastSourceLine = -1;
        _lastTranslationLine = -1;
        if (Visible && _sourceBox.Visible && _translation.Visible)
        {
            _scrollSyncTimer.Start();
        }
        else
        {
            _scrollSyncTimer.Stop();
        }
    }

    private void SyncScrollPositions()
    {
        if (_syncingScroll
            || !_sourceBox.Visible
            || !_sourceBox.IsHandleCreated
            || !_translation.IsHandleCreated)
        {
            return;
        }

        int sourceLine = GetFirstVisibleLine(_sourceBox);
        int translationLine = GetFirstVisibleLine(_translation);
        if (sourceLine == _lastSourceLine && translationLine == _lastTranslationLine)
        {
            return;
        }

        bool sourceChanged = _lastSourceLine >= 0 && sourceLine != _lastSourceLine;
        bool translationChanged = _lastTranslationLine >= 0 && translationLine != _lastTranslationLine;
        _lastSourceLine = sourceLine;
        _lastTranslationLine = translationLine;
        if (sourceChanged == translationChanged)
        {
            return;
        }

        _syncingScroll = true;
        try
        {
            if (sourceChanged)
            {
                ScrollToRatio(_sourceBox, _translation, sourceLine);
            }
            else
            {
                ScrollToRatio(_translation, _sourceBox, translationLine);
            }
        }
        finally
        {
            _syncingScroll = false;
        }

        _lastSourceLine = GetFirstVisibleLine(_sourceBox);
        _lastTranslationLine = GetFirstVisibleLine(_translation);
    }

    private static void ScrollToRatio(TextBox from, TextBox to, int fromLine)
    {
        int fromMax = GetMaxFirstLine(from);
        int toMax = GetMaxFirstLine(to);
        if (fromMax <= 0 || toMax <= 0)
        {
            return;
        }

        int fromPosition = Math.Clamp(fromLine, 0, fromMax);
        int target = (int)Math.Round(fromPosition * (double)toMax / fromMax);
        int current = GetFirstVisibleLine(to);
        int delta = target - current;
        if (delta != 0)
        {
            NativeMethods.SendMessage(
                to.Handle,
                NativeMethods.EM_LINESCROLL,
                IntPtr.Zero,
                new IntPtr(delta));
        }
    }

    private static int GetMaxFirstLine(TextBox box)
    {
        int lineCount = (int)NativeMethods.SendMessage(
            box.Handle,
            NativeMethods.EM_GETLINECOUNT,
            IntPtr.Zero,
            IntPtr.Zero);
        int lineHeight = Math.Max(1, box.Font.Height);
        int visibleLines = Math.Max(1, box.ClientSize.Height / lineHeight);
        return Math.Max(0, lineCount - visibleLines);
    }

    private static int GetFirstVisibleLine(TextBox box)
        => (int)NativeMethods.SendMessage(
            box.Handle,
            NativeMethods.EM_GETFIRSTVISIBLELINE,
            IntPtr.Zero,
            IntPtr.Zero);

    private void PositionNearAnchor()
    {
        Rectangle working = Screen.FromPoint(new Point(_anchor.X, _anchor.Y)).WorkingArea;
        int gap = (int)Math.Round(12 * _scale);
        int x = _anchor.Right + gap;
        int y = _anchor.Top - (int)Math.Round(6 * _scale);

        if (x + Width > working.Right)
        {
            x = _anchor.Left - Width - gap;
        }

        if (x < working.Left)
        {
            x = working.Left + (int)Math.Round(4 * _scale);
        }

        if (y + Height > working.Bottom)
        {
            y = working.Bottom - Height - (int)Math.Round(8 * _scale);
        }

        if (y < working.Top)
        {
            y = working.Top + (int)Math.Round(4 * _scale);
        }

        Location = new Point(x, y);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        Graphics graphics = e.Graphics;
        graphics.SmoothingMode = SmoothingMode.AntiAlias;

        using (var border = new Pen(_popupTheme.Border))
        {
            graphics.DrawRectangle(border, 0, 0, Width - 1, Height - 1);
        }

        int dot = Math.Max(4, (int)Math.Round(6 * _scale));
        int dotY = _headerRect.Top + (_headerRect.Height - dot) / 2;
        using (var accent = new SolidBrush(_popupTheme.Accent))
        {
            graphics.FillEllipse(accent, _pad, dotY, dot, dot);
        }

        TextRenderer.DrawText(
            graphics,
            _meta,
            _metaFont,
            _headerRect,
            _popupTheme.Muted,
            TextFormatFlags.Left
            | TextFormatFlags.VerticalCenter
            | TextFormatFlags.EndEllipsis
            | TextFormatFlags.NoPadding);

        if (_sourceBox.Visible && _dividerX > 0)
        {
            int inset = Math.Max(1, (int)Math.Round(2 * _scale));
            using var separator = new Pen(_popupTheme.Separator);
            graphics.DrawLine(
                separator,
                _dividerX,
                _sourceBox.Top + inset,
                _dividerX,
                _sourceBox.Bottom - inset);
        }

        TextRenderer.DrawText(
            graphics,
            "Esc 关闭",
            _metaFont,
            _footerHintRect,
            _popupTheme.Muted,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == NativeMethods.WM_MOUSEACTIVATE)
        {
            m.Result = NativeMethods.MA_NOACTIVATE;
            return;
        }

        base.WndProc(ref m);
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        try
        {
            int preference = NativeMethods.DWMWCP_ROUND;
            NativeMethods.DwmSetWindowAttribute(
                Handle,
                NativeMethods.DWMWA_WINDOW_CORNER_PREFERENCE,
                ref preference,
                sizeof(int));
        }
        catch
        {
            // Windows 10 不支持圆角，忽略
        }
    }

    protected override void OnDpiChanged(DpiChangedEventArgs e)
    {
        base.OnDpiChanged(e);
        ApplyLayout();
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            HidePopup();
            return;
        }

        base.OnFormClosing(e);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button == MouseButtons.Left && e.Y <= _headerRect.Bottom + (int)(6 * _scale))
        {
            _dragging = true;
            _dragStart = Cursor.Position;
            _dragOrigin = Location;
            Capture = true;
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (_dragging)
        {
            Point now = Cursor.Position;
            Location = new Point(
                _dragOrigin.X + now.X - _dragStart.X,
                _dragOrigin.Y + now.Y - _dragStart.Y);
            return;
        }

        Cursor = e.Y <= _headerRect.Bottom ? Cursors.SizeAll : Cursors.Default;
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (_dragging)
        {
            _dragging = false;
            Capture = false;
        }
    }

    private void OnGlobalMouseDown(Point screenPoint, uint eventTime)
    {
        if (!Visible)
        {
            return;
        }

        int elapsed = unchecked((int)(eventTime - (uint)_shownTick));
        if (elapsed < 0)
        {
            Log.Info("忽略弹窗显示前的鼠标事件");
            return;
        }

        if (!Bounds.Contains(screenPoint))
        {
            Log.Info($"关闭弹窗：点击窗外 {screenPoint.X},{screenPoint.Y}，窗口 {Bounds}");
            HidePopup();
        }
    }

    private void CopyTranslation()
    {
        if (string.IsNullOrEmpty(_translationText))
        {
            return;
        }

        try
        {
            Clipboard.SetText(_translationText);
            _copyButton.Text = "已复制";
            _copyTimer.Stop();
            _copyTimer.Start();
        }
        catch (Exception ex)
        {
            Log.Error("复制译文失败", ex);
        }
    }

    private static int MeasureHeight(string text, Font font, int width)
    {
        if (string.IsNullOrEmpty(text))
        {
            return font.Height;
        }

        return TextRenderer.MeasureText(
            text,
            font,
            new Size(Math.Max(1, width), int.MaxValue),
            TextFormatFlags.WordBreak | TextFormatFlags.NoPadding | TextFormatFlags.TextBoxControl).Height;
    }

    private static string ForDisplay(string text) => text.ReplaceLineEndings("\r\n");

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _hooks.Dispose();
            _hintTimer.Dispose();
            _copyTimer.Dispose();
            _scrollSyncTimer.Dispose();
            _metaFont.Dispose();
            _sourceFont.Dispose();
        }

        base.Dispose(disposing);
    }
}
