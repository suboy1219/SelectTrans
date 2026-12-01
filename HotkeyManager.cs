using System.Windows.Forms;

namespace SelectTrans;

internal sealed class HotkeyManager : IDisposable
{
    private const int HotkeyId = 0x534C;
    private readonly HotkeyWindow _window = new();

    public event Action? Pressed;

    public bool IsRegistered { get; private set; }

    public string Current { get; private set; } = "";

    public HotkeyManager()
    {
        _window.HotkeyPressed += () => Pressed?.Invoke();
    }

    public bool Register(string hotkey)
    {
        Unregister();

        if (!TryParse(hotkey, out uint modifiers, out uint vk))
        {
            return false;
        }

        if (!NativeMethods.RegisterHotKey(
                _window.Handle,
                HotkeyId,
                modifiers | NativeMethods.MOD_NOREPEAT,
                vk))
        {
            Log.Info($"热键注册失败：{hotkey}");
            return false;
        }

        IsRegistered = true;
        Current = FormatCanonical(hotkey);
        return true;
    }

    public void Unregister()
    {
        if (IsRegistered)
        {
            NativeMethods.UnregisterHotKey(_window.Handle, HotkeyId);
            IsRegistered = false;
        }
    }

    public static bool TryParse(string text, out uint modifiers, out uint vk)
    {
        modifiers = 0;
        vk = 0;

        string[] parts = text.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length < 2)
        {
            return false;
        }

        for (int i = 0; i < parts.Length - 1; i++)
        {
            switch (parts[i].ToLowerInvariant())
            {
                case "ctrl":
                case "control":
                    modifiers |= NativeMethods.MOD_CONTROL;
                    break;
                case "alt":
                    modifiers |= NativeMethods.MOD_ALT;
                    break;
                case "shift":
                    modifiers |= NativeMethods.MOD_SHIFT;
                    break;
                case "win":
                case "windows":
                    modifiers |= NativeMethods.MOD_WIN;
                    break;
                default:
                    return false;
            }
        }

        if (modifiers == 0)
        {
            return false;
        }

        string keyText = parts[^1];
        Keys key;
        if (!Enum.TryParse(keyText, ignoreCase: true, out key) || IsModifierKey(key))
        {
            if (keyText.Length == 1 && keyText[0] is >= '0' and <= '9')
            {
                key = Keys.D0 + (keyText[0] - '0');
            }
            else
            {
                key = keyText switch
                {
                    "`" => Keys.Oemtilde,
                    "-" => Keys.OemMinus,
                    "=" => Keys.Oemplus,
                    "[" => Keys.OemOpenBrackets,
                    "]" => Keys.OemCloseBrackets,
                    "\\" => Keys.OemPipe,
                    ";" => Keys.OemSemicolon,
                    "'" => Keys.OemQuotes,
                    "," => Keys.Oemcomma,
                    "." => Keys.OemPeriod,
                    "/" => Keys.OemQuestion,
                    _ => Keys.None
                };
            }
        }

        if (key == Keys.None)
        {
            return false;
        }

        vk = (uint)key;
        return true;
    }

    public static string Format(Keys key, Keys modifiers, bool win)
    {
        var parts = new List<string>();
        if ((modifiers & Keys.Control) != 0)
        {
            parts.Add("Ctrl");
        }

        if ((modifiers & Keys.Alt) != 0)
        {
            parts.Add("Alt");
        }

        if ((modifiers & Keys.Shift) != 0)
        {
            parts.Add("Shift");
        }

        if (win)
        {
            parts.Add("Win");
        }

        parts.Add(KeyName(key));
        return string.Join("+", parts);
    }

    private static string FormatCanonical(string text) => text.Trim();

    private static bool IsModifierKey(Keys key) => key is
        Keys.None or Keys.Control or Keys.ControlKey or Keys.LControlKey or Keys.RControlKey or
        Keys.Menu or Keys.Alt or Keys.LMenu or Keys.RMenu or
        Keys.Shift or Keys.ShiftKey or Keys.LShiftKey or Keys.RShiftKey or
        Keys.LWin or Keys.RWin;

    private static string KeyName(Keys key)
    {
        if (key is >= Keys.D0 and <= Keys.D9)
        {
            return ((char)('0' + (key - Keys.D0))).ToString();
        }

        return key switch
        {
            Keys.Oemtilde => "`",
            Keys.OemMinus => "-",
            Keys.Oemplus => "=",
            Keys.OemOpenBrackets => "[",
            Keys.OemCloseBrackets => "]",
            Keys.OemPipe => "\\",
            Keys.OemSemicolon => ";",
            Keys.OemQuotes => "'",
            Keys.Oemcomma => ",",
            Keys.OemPeriod => ".",
            Keys.OemQuestion => "/",
            _ => key.ToString()
        };
    }

    public void Dispose()
    {
        Unregister();
        _window.DestroyHandle();
    }

    private sealed class HotkeyWindow : NativeWindow
    {
        public event Action? HotkeyPressed;

        public HotkeyWindow()
        {
            CreateHandle(new CreateParams
            {
                Caption = "SelectTrans.Hotkey",
                Style = 0,
                ExStyle = 0
            });
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == NativeMethods.WM_HOTKEY)
            {
                HotkeyPressed?.Invoke();
                return;
            }

            base.WndProc(ref m);
        }
    }
}
