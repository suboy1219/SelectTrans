namespace SelectTrans;

internal sealed class SettingsForm : Form
{
    private readonly AppSettings _draft;
    private readonly Func<AppSettings, Task<string>> _tester;
    private readonly string _originalHotkey;
    private bool _built;
    private bool _positioned;
    private float _scale = 1f;

    private Panel _content = null!;
    private Label _title = null!;
    private Label _subtitle = null!;

    private CardPanel _interfaceCard = null!;
    private Label _interfaceTitle = null!;
    private Label _interfaceHint = null!;
    private UiField _urlField = null!;
    private UiField _appIdField = null!;
    private UiField _keyField = null!;

    private CardPanel _langCard = null!;
    private Label _langTitle = null!;
    private Label _sourceCaption = null!;
    private Label _targetCaption = null!;
    private UiSelect _sourceSelect = null!;
    private UiSelect _targetSelect = null!;

    private CardPanel _appearanceCard = null!;
    private Label _appearanceTitle = null!;
    private Label _themeCaption = null!;
    private Label _themeHint = null!;
    private UiSelect _themeSelect = null!;

    private CardPanel _behaviorCard = null!;
    private Label _behaviorTitle = null!;
    private Label _hotkeyCaption = null!;
    private UiHotkeyBox _hotkeyBox = null!;
    private Label _hotkeyTip = null!;
    private CheckBox _showSource = null!;
    private CheckBox _restoreClipboard = null!;
    private CheckBox _startWithWindows = null!;
    private CheckBox _checkForUpdates = null!;
    private Label _note = null!;

    private Panel _footer = null!;
    private Label _status = null!;
    private Button _testButton = null!;
    private Button _cancelButton = null!;
    private Button _saveButton = null!;

    public AppSettings? SavedSettings { get; private set; }

    public SettingsForm(AppSettings settings, Func<AppSettings, Task<string>> tester)
    {
        _draft = settings.Copy();
        _tester = tester;
        _originalHotkey = settings.Hotkey;

        Text = "划词译 · 设置";
        StartPosition = FormStartPosition.Manual;
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = true;
        BackColor = Theme.Bg;
        ForeColor = Theme.Text;
        Font = Theme.UiFont(9.5f);
        AutoScaleMode = AutoScaleMode.None;
        DoubleBuffered = true;
        Icon = TrayIcon.Shared;
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);

        try
        {
            int dark = 1;
            NativeMethods.DwmSetWindowAttribute(Handle, 20, ref dark, sizeof(int));
            NativeMethods.DwmSetWindowAttribute(Handle, 19, ref dark, sizeof(int));
        }
        catch
        {
        }
    }

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        if (_built)
        {
            return;
        }

        _built = true;
        _scale = DeviceDpi / 96f;
        UiMetrics.Scale = _scale;
        BuildUi();
        Activate();
    }

    protected override void OnDpiChanged(DpiChangedEventArgs e)
    {
        base.OnDpiChanged(e);
        if (!_built)
        {
            return;
        }

        _scale = DeviceDpi / 96f;
        UiMetrics.Scale = _scale;
        LayoutAll();
        _content.Invalidate(true);
    }

    private int S(int value) => (int)Math.Round(value * _scale);

    private void BuildUi()
    {
        int width = S(660);
        ClientSize = new Size(width, S(820));

        _content = new BufferedPanel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true,
            BackColor = Theme.Bg
        };

        _footer = new BufferedPanel
        {
            Dock = DockStyle.Fill,
            BackColor = Theme.Bg
        };
        _footer.Paint += (_, args) =>
        {
            using var pen = new Pen(Theme.Border);
            args.Graphics.DrawLine(pen, 0, 0, _footer.Width, 0);
        };

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = Theme.Bg
        };
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, S(78)));
        layout.Controls.Add(_content, 0, 0);
        layout.Controls.Add(_footer, 0, 1);
        Controls.Add(layout);

        _title = MakeLabel("划词译", Theme.Text, Theme.UiFont(16f, FontStyle.Bold), Theme.Bg);
        _subtitle = MakeLabel(
            "选中文字，按下热键，译文就在鼠标旁边。",
            Theme.Muted,
            Theme.UiFont(9f),
            Theme.Bg);
        _content.Controls.Add(_title);
        _content.Controls.Add(_subtitle);

        BuildInterfaceCard();
        BuildLanguageCard();
        BuildAppearanceCard();
        BuildBehaviorCard();
        BuildFooter();
        LayoutAll();
    }

    private void BuildInterfaceCard()
    {
        _interfaceCard = new CardPanel();
        _interfaceTitle = MakeLabel("翻译接口", Theme.Text, Theme.UiFont(10.5f, FontStyle.Bold), Theme.Card);

        _interfaceHint = MakeLabel(
            "填服务商给的接口地址和 API Key；百度还需要 APP ID。",
            Theme.Muted,
            Theme.UiFont(8.75f),
            Theme.Card);
        _interfaceHint.AutoSize = true;

        _urlField = new UiField("接口地址", "粘贴控制台里的接口地址", _draft.BaseUrl);
        _appIdField = new UiField("APP ID", "控制台「开发者信息」页的 APP ID", _draft.AppId);
        _keyField = new UiField("API Key", "粘贴 API Key", _draft.ApiKey);

        _interfaceCard.Controls.Add(_interfaceTitle);
        _interfaceCard.Controls.Add(_interfaceHint);
        _interfaceCard.Controls.Add(_urlField);
        _interfaceCard.Controls.Add(_appIdField);
        _interfaceCard.Controls.Add(_keyField);
        _content.Controls.Add(_interfaceCard);
    }

    private void BuildLanguageCard()
    {
        _langCard = new CardPanel();
        _langTitle = MakeLabel("语言", Theme.Text, Theme.UiFont(10.5f, FontStyle.Bold), Theme.Card);
        _sourceCaption = MakeLabel("源语言", Theme.Muted, Theme.UiFont(8.75f), Theme.Card);
        _targetCaption = MakeLabel("目标语言", Theme.Muted, Theme.UiFont(8.75f), Theme.Card);

        _sourceSelect = new UiSelect();
        _sourceSelect.SetItems(
            LanguageCodes.All.Select(x => (x.Name, x.Code)),
            _draft.SourceLang);

        _targetSelect = new UiSelect();
        _targetSelect.SetItems(
            LanguageCodes.Targets.Select(x => (x.Name, x.Code)),
            _draft.TargetLang);

        _langCard.Controls.Add(_langTitle);
        _langCard.Controls.Add(_sourceCaption);
        _langCard.Controls.Add(_targetCaption);
        _langCard.Controls.Add(_sourceSelect);
        _langCard.Controls.Add(_targetSelect);
        _content.Controls.Add(_langCard);
    }

    private void BuildAppearanceCard()
    {
        _appearanceCard = new CardPanel();
        _appearanceTitle = MakeLabel("外观", Theme.Text, Theme.UiFont(10.5f, FontStyle.Bold), Theme.Card);
        _themeCaption = MakeLabel("翻译弹窗主题", Theme.Muted, Theme.UiFont(8.75f), Theme.Card);
        _themeHint = MakeLabel(
            "只影响划词翻译弹窗，设置窗口保持深色。",
            Theme.Muted,
            Theme.UiFont(8.5f),
            Theme.Card);
        _themeHint.AutoSize = true;

        _themeSelect = new UiSelect();
        _themeSelect.SetItems(
            Theme.PopupThemes.Select(x => (x.Name, x.Id)),
            Theme.NormalizePopupThemeId(_draft.PopupThemeId));

        _appearanceCard.Controls.Add(_appearanceTitle);
        _appearanceCard.Controls.Add(_themeCaption);
        _appearanceCard.Controls.Add(_themeSelect);
        _appearanceCard.Controls.Add(_themeHint);
        _content.Controls.Add(_appearanceCard);
    }

    private void BuildBehaviorCard()
    {
        _behaviorCard = new CardPanel();
        _behaviorTitle = MakeLabel("触发与行为", Theme.Text, Theme.UiFont(10.5f, FontStyle.Bold), Theme.Card);
        _hotkeyCaption = MakeLabel("唤起热键", Theme.Muted, Theme.UiFont(8.75f), Theme.Card);

        _hotkeyBox = new UiHotkeyBox { Value = _draft.Hotkey };
        _hotkeyBox.HotkeyKeyDown += OnHotkeyKeyDown;

        _hotkeyTip = MakeLabel(
            "点进输入框，直接按下新的组合键",
            Theme.Muted,
            Theme.UiFont(8.75f),
            Theme.Card);
        _hotkeyTip.AutoSize = true;

        _showSource = new CheckBox
        {
            Text = "在译文左侧显示原文",
            Checked = _draft.ShowSource,
            AutoSize = true,
            FlatStyle = FlatStyle.Flat,
            BackColor = Theme.Card,
            ForeColor = Theme.Text,
            Font = Theme.UiFont(9.5f),
            Cursor = Cursors.Hand
        };

        _restoreClipboard = new CheckBox
        {
            Text = "Ctrl+C 取词后恢复剪贴板内容",
            Checked = _draft.RestoreClipboard,
            AutoSize = true,
            FlatStyle = FlatStyle.Flat,
            BackColor = Theme.Card,
            ForeColor = Theme.Text,
            Font = Theme.UiFont(9.5f),
            Cursor = Cursors.Hand
        };

        _startWithWindows = new CheckBox
        {
            Text = "随 Windows 自动启动",
            Checked = _draft.StartWithWindows,
            AutoSize = true,
            FlatStyle = FlatStyle.Flat,
            BackColor = Theme.Card,
            ForeColor = Theme.Text,
            Font = Theme.UiFont(9.5f),
            Cursor = Cursors.Hand
        };

        _checkForUpdates = new CheckBox
        {
            Text = "启动时自动检查更新（仍可手动检查）",
            Checked = _draft.CheckForUpdatesOnStartup,
            AutoSize = true,
            FlatStyle = FlatStyle.Flat,
            BackColor = Theme.Card,
            ForeColor = Theme.Text,
            Font = Theme.UiFont(9.5f),
            Cursor = Cursors.Hand
        };

        _note = MakeLabel(
            "取词会优先通过 UI Automation 读取选区，读不到时再模拟 Ctrl+C；个别程序（以管理员身份运行的窗口、部分游戏和终端）可能取不到。",
            Theme.Muted,
            Theme.UiFont(8.5f),
            Theme.Card);
        _note.AutoSize = true;

        _behaviorCard.Controls.Add(_behaviorTitle);
        _behaviorCard.Controls.Add(_hotkeyCaption);
        _behaviorCard.Controls.Add(_hotkeyBox);
        _behaviorCard.Controls.Add(_hotkeyTip);
        _behaviorCard.Controls.Add(_showSource);
        _behaviorCard.Controls.Add(_restoreClipboard);
        _behaviorCard.Controls.Add(_startWithWindows);
        _behaviorCard.Controls.Add(_checkForUpdates);
        _behaviorCard.Controls.Add(_note);
        _content.Controls.Add(_behaviorCard);
    }

    private void BuildFooter()
    {
        _status = new Label
        {
            AutoSize = false,
            AutoEllipsis = true,
            BackColor = Theme.Bg,
            ForeColor = Theme.Muted,
            Font = Theme.UiFont(9f),
            TextAlign = ContentAlignment.MiddleLeft
        };

        _testButton = MakeButton("测试接口", false);
        _testButton.Click += OnTestClick;

        _cancelButton = MakeButton("取消", false);
        _cancelButton.Click += (_, _) =>
        {
            DialogResult = DialogResult.Cancel;
            Close();
        };

        _saveButton = MakeButton("保存", true);
        _saveButton.Click += OnSaveClick;

        _footer.Controls.Add(_status);
        _footer.Controls.Add(_testButton);
        _footer.Controls.Add(_cancelButton);
        _footer.Controls.Add(_saveButton);

        CancelButton = _cancelButton;
    }

    private static Button MakeButton(string text, bool accent)
    {
        var button = new Button
        {
            Text = text,
            FlatStyle = FlatStyle.Flat,
            BackColor = accent ? Theme.Accent : Theme.Card,
            ForeColor = accent ? Color.White : Theme.Text,
            Font = Theme.UiFont(9.5f, FontStyle.Bold),
            UseVisualStyleBackColor = false,
            Cursor = Cursors.Hand
        };
        button.FlatAppearance.BorderSize = accent ? 0 : 1;
        button.FlatAppearance.BorderColor = Theme.FieldBorder;
        button.FlatAppearance.MouseOverBackColor = accent ? Theme.AccentHover : Theme.ButtonHover;
        button.FlatAppearance.MouseDownBackColor = accent
            ? Color.FromArgb(62, 112, 198)
            : Theme.ButtonDown;
        return button;
    }

    private void LayoutAll()
    {
        int targetWidth = S(660);
        int width = targetWidth - S(56) - S(18);
        int x = S(28);
        int y = S(14);

        _title.SetBounds(x, y, width, S(32));
        y += S(34);
        _subtitle.SetBounds(x, y, width, S(18));
        y += S(26);

        y += LayoutInterfaceCard(x, y, width) + S(12);
        y += LayoutLanguageCard(x, y, width) + S(12);
        y += LayoutAppearanceCard(x, y, width) + S(12);
        y += LayoutBehaviorCard(x, y, width) + S(18);

        _content.AutoScrollMinSize = new Size(0, y);

        int chrome = Height - ClientSize.Height;
        Screen screen = Screen.FromPoint(Cursor.Position);
        int maxHeight = screen.WorkingArea.Height - chrome - S(36);
        int target = Math.Max(S(520), Math.Min(y + S(78) + S(12), maxHeight));

        MinimumSize = Size.Empty;
        MaximumSize = Size.Empty;
        ClientSize = new Size(targetWidth, target);
        MinimumSize = Size;
        MaximumSize = Size;

        if (!_positioned)
        {
            Location = new Point(
                screen.WorkingArea.Left + Math.Max(0, (screen.WorkingArea.Width - Width) / 2),
                screen.WorkingArea.Top + Math.Max(0, (screen.WorkingArea.Height - Height) / 2));
            _positioned = true;
        }
        else
        {
            Rectangle work = Screen.FromControl(this).WorkingArea;
            int left = Math.Clamp(Left, work.Left, Math.Max(work.Left, work.Right - Width));
            int top = Math.Clamp(Top, work.Top, Math.Max(work.Top, work.Bottom - Height));
            Location = new Point(left, top);
        }

        LayoutFooter();
        _content.Invalidate(true);
    }

    private int LayoutInterfaceCard(int x, int y, int width)
    {
        int pad = S(18);
        int inner = width - pad * 2;
        int cy = pad;

        _interfaceTitle.SetBounds(pad, cy, inner, S(22));
        cy += S(32);

        _interfaceHint.MaximumSize = new Size(inner, 0);
        _interfaceHint.Location = new Point(pad, cy);
        _interfaceHint.PerformLayout();
        cy += _interfaceHint.Height + S(12);

        _urlField.SetBounds(pad, cy, inner, _urlField.Height);
        cy += _urlField.Height + S(10);

        _appIdField.SetBounds(pad, cy, inner, _appIdField.Height);
        cy += _appIdField.Height + S(10);

        _keyField.SetBounds(pad, cy, inner, _keyField.Height);
        cy += _keyField.Height + pad;

        _interfaceCard.SetBounds(x, y, width, cy);
        return cy;
    }

    private int LayoutLanguageCard(int x, int y, int width)
    {
        int pad = S(18);
        int inner = width - pad * 2;
        int gap = S(14);
        int column = (inner - gap) / 2;
        int cy = pad;

        _langTitle.SetBounds(pad, cy, inner, S(22));
        cy += S(32);

        _sourceCaption.SetBounds(pad, cy, column, S(18));
        _targetCaption.SetBounds(pad + column + gap, cy, column, S(18));
        cy += S(22);

        _sourceSelect.SetBounds(pad, cy, column, S(40));
        _targetSelect.SetBounds(pad + column + gap, cy, column, S(40));
        cy += S(40) + pad;

        _langCard.SetBounds(x, y, width, cy);
        return cy;
    }

    private int LayoutAppearanceCard(int x, int y, int width)
    {
        int pad = S(18);
        int inner = width - pad * 2;
        int captionWidth = S(96);
        int cy = pad;

        _appearanceTitle.SetBounds(pad, cy, inner, S(22));
        cy += S(32);

        _themeCaption.SetBounds(pad, cy + S(10), captionWidth, S(18));
        _themeSelect.SetBounds(pad + captionWidth + S(14), cy, S(240), S(40));
        cy += S(40) + S(8);

        _themeHint.MaximumSize = new Size(inner, 0);
        _themeHint.Location = new Point(pad, cy);
        _themeHint.PerformLayout();
        cy += _themeHint.Height + pad;

        _appearanceCard.SetBounds(x, y, width, cy);
        return cy;
    }

    private int LayoutBehaviorCard(int x, int y, int width)
    {
        int pad = S(18);
        int inner = width - pad * 2;
        int cy = pad;

        _behaviorTitle.SetBounds(pad, cy, inner, S(22));
        cy += S(32);

        _hotkeyCaption.SetBounds(pad, cy, inner, S(18));
        cy += S(22);

        _hotkeyBox.SetBounds(pad, cy, S(240), S(40));
        _hotkeyTip.MaximumSize = new Size(Math.Max(S(80), inner - S(252)), 0);
        _hotkeyTip.Location = new Point(pad + S(252), cy + S(10));
        _hotkeyTip.PerformLayout();
        cy += S(40) + S(18);

        _showSource.Location = new Point(pad, cy);
        cy += _showSource.Height + S(10);

        _restoreClipboard.Location = new Point(pad, cy);
        cy += _restoreClipboard.Height + S(10);

        _startWithWindows.Location = new Point(pad, cy);
        cy += _startWithWindows.Height + S(10);

        _checkForUpdates.Location = new Point(pad, cy);
        cy += _checkForUpdates.Height + S(16);

        _note.MaximumSize = new Size(inner, 0);
        _note.Location = new Point(pad, cy);
        _note.PerformLayout();
        cy += _note.Height + pad;

        _behaviorCard.SetBounds(x, y, width, cy);
        return cy;
    }

    private void LayoutFooter()
    {
        int width = ClientSize.Width;
        int saveWidth = S(96);
        int cancelWidth = S(84);
        int testWidth = S(108);
        int gap = S(10);
        int right = width - S(28);
        int top = (S(78) - S(38)) / 2;

        int saveX = right - saveWidth;
        int cancelX = saveX - gap - cancelWidth;
        int testX = cancelX - gap - testWidth;

        _saveButton.SetBounds(saveX, top, saveWidth, S(38));
        _cancelButton.SetBounds(cancelX, top, cancelWidth, S(38));
        _testButton.SetBounds(testX, top, testWidth, S(38));
        _status.SetBounds(S(28), top, Math.Max(S(80), testX - S(28) - S(12)), S(38));
    }

    private static Label MakeLabel(string text, Color foreColor, Font font, Color backColor) => new()
    {
        Text = text,
        AutoSize = false,
        BackColor = backColor,
        ForeColor = foreColor,
        Font = font
    };

    private void OnHotkeyKeyDown(object? sender, KeyEventArgs e)
    {
        e.SuppressKeyPress = true;
        e.Handled = true;

        Keys key = e.KeyCode;
        if (key is Keys.ControlKey or Keys.LControlKey or Keys.RControlKey
            or Keys.Menu or Keys.LMenu or Keys.RMenu
            or Keys.ShiftKey or Keys.LShiftKey or Keys.RShiftKey
            or Keys.LWin or Keys.RWin or Keys.None)
        {
            return;
        }

        Keys modifiers = Control.ModifierKeys & (Keys.Control | Keys.Alt | Keys.Shift);
        bool win = NativeMethods.IsKeyDown(NativeMethods.VK_LWIN)
            || NativeMethods.IsKeyDown(NativeMethods.VK_RWIN);

        if (modifiers == Keys.None && !win)
        {
            SetStatus("热键至少需要 Ctrl / Alt / Shift / Win 中的一个修饰键。", true);
            return;
        }

        _hotkeyBox.Value = HotkeyManager.Format(key, modifiers, win);
        SetStatus("热键已设置，保存后生效。", false);
    }

    private void ReadForm()
    {
        _draft.BaseUrl = _urlField.Value;
        _draft.AppId = _appIdField.Value;
        _draft.ApiKey = _keyField.Value;
        _draft.Provider = string.IsNullOrWhiteSpace(_draft.BaseUrl) ? "mymemory" : "custom";
        _draft.SourceLang = _sourceSelect.SelectedValue ?? "auto";
        _draft.TargetLang = _targetSelect.SelectedValue ?? "zh-Hans";
        _draft.PopupThemeId = _themeSelect.SelectedValue ?? "dark";
        _draft.Hotkey = _hotkeyBox.Value.Trim();
        _draft.ShowSource = _showSource.Checked;
        _draft.RestoreClipboard = _restoreClipboard.Checked;
        _draft.StartWithWindows = _startWithWindows.Checked;
        _draft.CheckForUpdatesOnStartup = _checkForUpdates.Checked;
    }

    private void OnSaveClick(object? sender, EventArgs e)
    {
        ReadForm();

        if (!HotkeyManager.TryParse(_draft.Hotkey, out _, out _))
        {
            SetStatus("热键格式无效，点热键输入框重新按一次组合键。", true);
            return;
        }

        if (!string.Equals(_draft.Hotkey, _originalHotkey, StringComparison.OrdinalIgnoreCase))
        {
            using var probe = new HotkeyManager();
            if (!probe.Register(_draft.Hotkey))
            {
                SetStatus("这个热键已被其他程序占用，请换一个组合。", true);
                return;
            }
        }

        if (!StartupManager.TrySetEnabled(_draft.StartWithWindows, out string startupError))
        {
            SetStatus(startupError, true);
            return;
        }

        SavedSettings = _draft;
        DialogResult = DialogResult.OK;
        Close();
    }

    private async void OnTestClick(object? sender, EventArgs e)
    {
        ReadForm();
        _testButton.Enabled = false;
        _testButton.Text = "测试中…";
        SetStatus("正在请求翻译接口…", false);

        try
        {
            string result = await _tester(_draft.Copy());
            if (!IsDisposed)
            {
                SetStatus("接口可用，返回：" + Http.Truncate(result.ReplaceLineEndings(" "), 60), false, true);
            }
        }
        catch (Exception ex)
        {
            Log.Error("测试接口失败", ex);
            if (!IsDisposed)
            {
                SetStatus("测试失败：" + Http.Truncate(ex.Message.ReplaceLineEndings(" "), 90), true);
            }
        }
        finally
        {
            if (!IsDisposed)
            {
                _testButton.Enabled = true;
                _testButton.Text = "测试接口";
            }
        }
    }

    private void SetStatus(string text, bool error, bool success = false)
    {
        if (_status is null)
        {
            return;
        }

        _status.Text = text;
        _status.ForeColor = error
            ? Theme.Error
            : success
                ? Theme.Success
                : Theme.Muted;
    }
}
