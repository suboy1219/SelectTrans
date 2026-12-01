using System.Diagnostics;
using System.Windows.Forms;

namespace SelectTrans;

internal sealed class TrayContext : ApplicationContext
{
    private readonly NotifyIcon _tray;
    private readonly ContextMenuStrip _menu;
    private readonly ToolStripMenuItem _pauseItem;
    private readonly HotkeyManager _hotkey = new();
    private readonly PopupForm _popup;
    private AppSettings _settings;
    private TranslationService _service;
    private SettingsForm? _settingsForm;
    private CancellationTokenSource? _cts;
    private bool _pauseEventGuard;

    public TrayContext()
    {
        bool firstRun = !SettingsStore.Exists;
        _settings = SettingsStore.Load();
        _service = new TranslationService(_settings);

        _popup = new PopupForm(_settings);
        _popup.SettingsRequested += () => BeginInvokeUi(OpenSettings);
        _popup.Hidden += () =>
        {
            Log.Info("弹窗隐藏");
            _cts?.Cancel();
        };
        _popup.VisibleChanged += (_, _) => Log.Info($"弹窗可见性：{_popup.Visible}");

        _menu = new ContextMenuStrip();
        _menu.Items.Add("设置…", null, (_, _) => BeginInvokeUi(OpenSettings));
        _menu.Items.Add("翻译剪贴板", null, (_, _) => BeginInvokeUi(() => _ = TranslateClipboardAsync()));
        _menu.Items.Add(new ToolStripSeparator());
        _pauseItem = new ToolStripMenuItem("暂停热键") { CheckOnClick = true };
        _pauseItem.CheckedChanged += OnPauseChanged;
        _menu.Items.Add(_pauseItem);
        _menu.Items.Add("打开数据目录", null, (_, _) => BeginInvokeUi(OpenDataDir));
        _menu.Items.Add(new ToolStripSeparator());
        _menu.Items.Add("退出", null, (_, _) => BeginInvokeUi(ExitApp));

        _tray = new NotifyIcon
        {
            Icon = TrayIcon.Shared,
            Text = "划词译 — 选中文字后按 " + _settings.Hotkey,
            ContextMenuStrip = _menu,
            Visible = true
        };
        _tray.DoubleClick += (_, _) => BeginInvokeUi(OpenSettings);

        if (!StartupManager.TrySetEnabled(_settings.StartWithWindows, out string startupError))
        {
            ShowBalloon("开机启动设置失败", startupError, ToolTipIcon.Warning);
        }

        _hotkey.Pressed += () => _ = OnHotkeyAsync();
        if (!_hotkey.Register(_settings.Hotkey))
        {
            _tray.Text = "划词译 — 热键未注册";
            ShowBalloon(
                "热键注册失败",
                $"{_settings.Hotkey} 可能已被其他程序占用，请在设置里换一个组合。",
                ToolTipIcon.Warning);
        }

        if (firstRun)
        {
            var timer = new System.Windows.Forms.Timer { Interval = 800 };
            timer.Tick += (_, _) =>
            {
                timer.Stop();
                timer.Dispose();
                ShowBalloon(
                    "划词译已启动",
                    $"选中文字后按 {_settings.Hotkey}，就能在鼠标旁看到翻译。右键托盘图标可进入设置。",
                    ToolTipIcon.Info);
            };
            timer.Start();
        }
    }

    private void BeginInvokeUi(Action action)
    {
        if (_popup.IsDisposed)
        {
            return;
        }

        _popup.BeginInvoke(action);
    }

    private async Task OnHotkeyAsync()
    {
        try
        {
            if (_popup.Visible)
            {
                _cts?.Cancel();
                _popup.HidePopup();
                return;
            }

            if (SelectionCapture.IsOwnProcessForeground())
            {
                return;
            }

            Log.Info("触发划词");
            _cts?.Cancel();
            var cts = new CancellationTokenSource();
            _cts = cts;

            Rectangle anchor = SelectionCapture.GetAnchor();
            _popup.ShowLoading(anchor, BuildMeta(null));

            CaptureResult result = await SelectionCapture.CaptureAsync(
                _settings.MaxChars,
                _settings.RestoreClipboard,
                cts.Token);

            if (cts.IsCancellationRequested)
            {
                return;
            }

            Log.Info($"取词结果：{result.Status}，{result.Text.Length} 字符");
            switch (result.Status)
            {
                case CaptureStatus.Success:
                    _popup.SetSource(result.Text, BuildMeta(null));
                    await TranslateAndShowAsync(result.Text, cts);
                    break;
                case CaptureStatus.NoSelection:
                    _popup.ShowHint(
                        "没有检测到选中文字",
                        $"先选中一段文字，再按 {_settings.Hotkey}。",
                        anchor);
                    break;
                case CaptureStatus.Empty:
                    _popup.ShowHint("选中的内容为空", "换一段文字再试试。", anchor);
                    break;
                default:
                    _popup.ShowHint(
                        "读取失败",
                        result.Message ?? "无法读取选中文字。可以先按 Ctrl+C，再用「翻译剪贴板」。",
                        anchor);
                    break;
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            Log.Error("划词翻译失败", ex);
            if (!_popup.IsDisposed)
            {
                _popup.ShowError(Friendly(ex), BuildMeta(null));
            }
        }
    }

    private async Task TranslateAndShowAsync(string text, CancellationTokenSource cts)
    {
        try
        {
            Log.Info("开始请求翻译");
            TranslationResult result = await _service.TranslateAsync(text, cts.Token);
            if (!cts.IsCancellationRequested)
            {
                Log.Info($"翻译成功：{result.Provider}，{result.Text.Length} 字符");
                _popup.ShowResult(result.Text, BuildMeta(result.DetectedSource, result.Provider));
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            Log.Error("翻译请求失败", ex);
            if (!cts.IsCancellationRequested)
            {
                _popup.ShowError(Friendly(ex), BuildMeta(null));
            }
        }
    }

    private async Task TranslateClipboardAsync()
    {
        try
        {
            string? text = null;
            try
            {
                if (Clipboard.ContainsText())
                {
                    text = Clipboard.GetText();
                }
            }
            catch (Exception ex)
            {
                Log.Error("读取剪贴板失败", ex);
            }

            if (string.IsNullOrWhiteSpace(text))
            {
                ShowBalloon("划词译", "剪贴板里没有文本。", ToolTipIcon.Info);
                return;
            }

            text = text.Trim();
            if (text.Length > _settings.MaxChars)
            {
                text = text[.._settings.MaxChars];
            }

            _cts?.Cancel();
            var cts = new CancellationTokenSource();
            _cts = cts;

            Rectangle anchor = SelectionCapture.GetAnchor();
            _popup.ShowLoading(anchor, BuildMeta(null));
            _popup.SetSource(text, BuildMeta(null));
            await TranslateAndShowAsync(text, cts);
        }
        catch (Exception ex)
        {
            Log.Error("翻译剪贴板失败", ex);
            _popup.ShowError(Friendly(ex), BuildMeta(null));
        }
    }

    private void OpenSettings()
    {
        if (_settingsForm is { IsDisposed: false, Visible: true })
        {
            _settingsForm.Activate();
            return;
        }

        using var form = new SettingsForm(_settings, s => TranslationService.TestAsync(s));
        _settingsForm = form;
        try
        {
            if (form.ShowDialog() == DialogResult.OK && form.SavedSettings is { } saved)
            {
                ApplySettings(saved);
            }
        }
        finally
        {
            _settingsForm = null;
        }
    }

    private void ApplySettings(AppSettings settings)
    {
        _settings = settings;
        try
        {
            SettingsStore.Save(settings);
        }
        catch (Exception ex)
        {
            Log.Error("保存设置失败", ex);
            MessageBox.Show(
                "设置保存失败：" + ex.Message,
                "划词译",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
        }

        _service = new TranslationService(settings);
        _popup.ApplySettings(settings);

        if (!StartupManager.TrySetEnabled(settings.StartWithWindows, out string startupError))
        {
            ShowBalloon("开机启动设置失败", startupError, ToolTipIcon.Warning);
        }

        if (_pauseItem.Checked)
        {
            _hotkey.Unregister();
            _tray.Text = "划词译 — 已暂停";
            return;
        }

        if (!_hotkey.Register(settings.Hotkey))
        {
            ShowBalloon(
                "热键注册失败",
                $"{settings.Hotkey} 可能已被占用，请在设置里换一个组合。",
                ToolTipIcon.Warning);
            return;
        }

        _tray.Text = $"划词译 — 选中文字后按 {settings.Hotkey}";
    }

    private void OnPauseChanged(object? sender, EventArgs e)
    {
        if (_pauseEventGuard)
        {
            return;
        }

        if (_pauseItem.Checked)
        {
            _hotkey.Unregister();
            _tray.Text = "划词译 — 已暂停";
            return;
        }

        if (!_hotkey.Register(_settings.Hotkey))
        {
            _pauseEventGuard = true;
            _pauseItem.Checked = true;
            _pauseEventGuard = false;
            _tray.Text = "划词译 — 已暂停";
            ShowBalloon(
                "热键注册失败",
                $"{_settings.Hotkey} 可能已被占用，请在设置里换一个组合。",
                ToolTipIcon.Warning);
            return;
        }

        _tray.Text = $"划词译 — 选中文字后按 {_settings.Hotkey}";
    }

    private string BuildMeta(string? detectedSource, string? provider = null)
    {
        string source = detectedSource ?? _settings.SourceLang;
        string sourceName = source == "auto" ? "自动" : LanguageCodes.Name(source);
        string targetName = LanguageCodes.Name(_settings.TargetLang);
        string providerName = provider ?? Providers.DisplayName(_settings.Provider);
        return $"{sourceName} → {targetName} · {providerName}";
    }

    private static string Friendly(Exception ex) => ex switch
    {
        TranslationException => ex.Message,
        TaskCanceledException => "请求超时。检查网络，或把接口地址换成可访问的域名。",
        HttpRequestException http => "网络请求失败：" + http.Message,
        _ => ex.Message
    };

    private void OpenDataDir()
    {
        try
        {
            Directory.CreateDirectory(SettingsStore.DataDir);
            Process.Start(new ProcessStartInfo
            {
                FileName = "explorer.exe",
                Arguments = '"' + SettingsStore.DataDir + '"',
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            Log.Error("打开数据目录失败", ex);
        }
    }

    private void ShowBalloon(string title, string text, ToolTipIcon icon)
    {
        _tray.ShowBalloonTip(4500, title, text, icon);
    }

    private void ExitApp()
    {
        _cts?.Cancel();
        _tray.Visible = false;
        _tray.Dispose();
        _hotkey.Dispose();
        _popup.Dispose();
        _settingsForm?.Dispose();
        ExitThread();
    }
}
