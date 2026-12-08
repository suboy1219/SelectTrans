using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace SelectTrans;

internal enum CaptureStatus
{
    Success,
    NoSelection,
    Empty,
    Error
}

internal sealed record CaptureResult(
    CaptureStatus Status,
    string Text = "",
    Rectangle Anchor = default,
    string? Message = null);

internal static class SelectionCapture
{
    public static Rectangle GetAnchor()
    {
        try
        {
            var info = new NativeMethods.GUITHREADINFO
            {
                cbSize = Marshal.SizeOf<NativeMethods.GUITHREADINFO>()
            };

            if (NativeMethods.GetGUIThreadInfo(0, ref info)
                && info.hwndCaret != IntPtr.Zero
                && info.rcCaret.Bottom > info.rcCaret.Top)
            {
                var point = new NativeMethods.POINT
                {
                    X = info.rcCaret.Left,
                    Y = info.rcCaret.Top
                };

                if (NativeMethods.ClientToScreen(info.hwndCaret, ref point))
                {
                    int height = Math.Max(info.rcCaret.Bottom - info.rcCaret.Top, 14);
                    return new Rectangle(point.X, point.Y, 1, height);
                }
            }
        }
        catch (Exception ex)
        {
            Log.Error("读取光标位置失败", ex);
        }

        NativeMethods.GetCursorPos(out NativeMethods.POINT cursor);
        return new Rectangle(cursor.X, cursor.Y, 1, 1);
    }

    public static bool IsOwnProcessForeground()
    {
        IntPtr foreground = NativeMethods.GetForegroundWindow();
        if (foreground == IntPtr.Zero)
        {
            return false;
        }

        NativeMethods.GetWindowThreadProcessId(foreground, out uint processId);
        return processId == (uint)Environment.ProcessId;
    }

    public static async Task<CaptureResult> CaptureAsync(
        int maxChars,
        bool restoreClipboard,
        CancellationToken ct)
    {
        Rectangle anchor = GetAnchor();
        IntPtr foreground = NativeMethods.GetForegroundWindow();

        string? uiaText = await TryReadSelectionViaUiaAsync(foreground, maxChars, ct);
        ct.ThrowIfCancellationRequested();

        if (!string.IsNullOrWhiteSpace(uiaText))
        {
            string normalizedUia = Normalize(uiaText, maxChars);
            if (!string.IsNullOrWhiteSpace(normalizedUia))
            {
                Log.Info($"UIA 取词成功：{normalizedUia.Length} 字符");
                return new CaptureResult(CaptureStatus.Success, normalizedUia, anchor);
            }
        }

        Log.Info("UIA 未取到选区，回退 Ctrl+C");

        await WaitModifiersReleasedAsync(800, ct);
        ct.ThrowIfCancellationRequested();

        ClipboardSnapshot snapshot = ClipboardSnapshot.Capture();

        uint sequence = NativeMethods.GetClipboardSequenceNumber();
        bool clipboardChanged = false;
        string text = "";

        try
        {
            SendCtrlC();
            clipboardChanged = await WaitForClipboardChangeAsync(sequence, 900, ct);
            if (clipboardChanged)
            {
                await Task.Delay(40, ct);
                text = ReadClipboardText();
            }
        }
        finally
        {
            if (clipboardChanged && restoreClipboard)
            {
                snapshot.Restore();
            }
        }

        ct.ThrowIfCancellationRequested();

        if (!clipboardChanged)
        {
            Log.Info($"取词失败：前台进程 {GetProcessName(foreground)}");
            return new CaptureResult(CaptureStatus.NoSelection, Anchor: anchor);
        }

        text = Normalize(text, maxChars);
        if (string.IsNullOrWhiteSpace(text))
        {
            return new CaptureResult(CaptureStatus.Empty, Anchor: anchor);
        }

        return new CaptureResult(CaptureStatus.Success, text, anchor);
    }

    private static async Task<string?> TryReadSelectionViaUiaAsync(
        IntPtr foreground,
        int maxChars,
        CancellationToken ct)
    {
        var result = new TaskCompletionSource<string?>(
            TaskCreationOptions.RunContinuationsAsynchronously);

        var thread = new Thread(() =>
        {
            try
            {
                result.TrySetResult(UiaSelectionReader.TryRead(foreground, maxChars));
            }
            catch (Exception ex)
            {
                Log.Error("UIA 取词失败", ex);
                result.TrySetResult(null);
            }
        })
        {
            IsBackground = true,
            Name = "SelectTrans.UIA"
        };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();

        Task completed = await Task.WhenAny(
            result.Task,
            Task.Delay(TimeSpan.FromMilliseconds(800), ct)).ConfigureAwait(false);

        if (completed != result.Task)
        {
            ct.ThrowIfCancellationRequested();
            Log.Info("UIA 取词超时");
            return null;
        }

        return await result.Task.ConfigureAwait(false);
    }

    private static async Task WaitModifiersReleasedAsync(int timeoutMs, CancellationToken ct)
    {
        var watch = Stopwatch.StartNew();
        while (watch.ElapsedMilliseconds < timeoutMs)
        {
            bool held = NativeMethods.IsKeyDown(NativeMethods.VK_CONTROL)
                || NativeMethods.IsKeyDown(NativeMethods.VK_MENU)
                || NativeMethods.IsKeyDown(NativeMethods.VK_SHIFT)
                || NativeMethods.IsKeyDown(NativeMethods.VK_LWIN)
                || NativeMethods.IsKeyDown(NativeMethods.VK_RWIN);
            if (!held)
            {
                return;
            }

            await Task.Delay(15, ct);
        }
    }

    private static void SendCtrlC()
    {
        NativeMethods.SendKey(NativeMethods.VK_CONTROL, false);
        Thread.Sleep(8);
        NativeMethods.SendKey(NativeMethods.VK_C, false);
        Thread.Sleep(12);
        NativeMethods.SendKey(NativeMethods.VK_C, true);
        Thread.Sleep(8);
        NativeMethods.SendKey(NativeMethods.VK_CONTROL, true);
    }

    private static async Task<bool> WaitForClipboardChangeAsync(
        uint sequence,
        int timeoutMs,
        CancellationToken ct)
    {
        var watch = Stopwatch.StartNew();
        while (watch.ElapsedMilliseconds < timeoutMs)
        {
            if (NativeMethods.GetClipboardSequenceNumber() != sequence)
            {
                return true;
            }

            await Task.Delay(20, ct);
        }

        return false;
    }

    private static string ReadClipboardText()
    {
        for (int attempt = 0; attempt < 6; attempt++)
        {
            try
            {
                if (Clipboard.ContainsText())
                {
                    return Clipboard.GetText();
                }
            }
            catch (Exception ex)
            {
                Log.Error("读取剪贴板失败", ex);
            }

            Thread.Sleep(30);
        }

        return "";
    }

    private static string Normalize(string text, int maxChars)
    {
        text = text
            .Replace("\uFFFC", "", StringComparison.Ordinal)
            .Replace('\u00A0', ' ')
            .Replace("\r\n", "\n")
            .Replace('\r', '\n')
            .Trim();
        while (text.Contains("\n\n\n", StringComparison.Ordinal))
        {
            text = text.Replace("\n\n\n", "\n\n");
        }

        if (text.Length > maxChars)
        {
            text = text[..maxChars];
        }

        return text;
    }

    private static string GetProcessName(IntPtr window)
    {
        try
        {
            NativeMethods.GetWindowThreadProcessId(window, out uint processId);
            return processId == 0
                ? "unknown"
                : Process.GetProcessById((int)processId).ProcessName;
        }
        catch
        {
            return "unknown";
        }
    }
}
