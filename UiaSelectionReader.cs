using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Automation;
using System.Windows.Automation.Text;

namespace SelectTrans;

internal static class UiaSelectionReader
{
    public static string? TryRead(IntPtr foreground, int maxChars)
    {
        if (foreground == IntPtr.Zero || maxChars <= 0)
        {
            return null;
        }

        try
        {
            NativeMethods.GetWindowThreadProcessId(foreground, out uint foregroundPid);
            if (foregroundPid == (uint)Environment.ProcessId)
            {
                return null;
            }

            AutomationElement root = AutomationElement.FromHandle(foreground);

            AutomationElement? focused = null;
            try
            {
                focused = AutomationElement.FocusedElement;
                if (focused is not null
                    && foregroundPid != 0
                    && focused.Current.ProcessId != (int)foregroundPid)
                {
                    focused = null;
                }
            }
            catch (Exception ex) when (IsExpectedUiaException(ex))
            {
            }

            string? text = ReadFromElement(focused, maxChars);
            if (text is not null)
            {
                return text;
            }

            AutomationElement? current = focused;
            for (int depth = 0; depth < 4 && current is not null; depth++)
            {
                try
                {
                    current = TreeWalker.ControlViewWalker.GetParent(current);
                }
                catch (Exception ex) when (IsExpectedUiaException(ex))
                {
                    current = null;
                }

                if (current is null)
                {
                    break;
                }

                text = ReadFromElement(current, maxChars);
                if (text is not null)
                {
                    return text;
                }
            }

            AutomationElementCollection documents;
            try
            {
                documents = root.FindAll(
                    TreeScope.Descendants,
                    new PropertyCondition(
                        AutomationElement.ControlTypeProperty,
                        ControlType.Document));
            }
            catch (Exception ex) when (IsExpectedUiaException(ex))
            {
                return null;
            }

            foreach (AutomationElement document in documents)
            {
                text = ReadFromElement(document, maxChars);
                if (text is not null)
                {
                    return text;
                }
            }
        }
        catch (Exception ex)
        {
            Log.Error("UIA 读取选区失败", ex);
        }

        return null;
    }

    private static string? ReadFromElement(AutomationElement? element, int maxChars)
    {
        if (element is null)
        {
            return null;
        }

        try
        {
            if (element.Current.IsPassword)
            {
                return null;
            }

            if (!element.TryGetCurrentPattern(TextPattern.Pattern, out object patternObject)
                || patternObject is not TextPattern pattern)
            {
                return null;
            }

            TextPatternRange[] ranges = pattern.GetSelection();
            if (ranges.Length == 0)
            {
                return null;
            }

            var builder = new StringBuilder();
            foreach (TextPatternRange range in ranges)
            {
                if (builder.Length > 0)
                {
                    builder.Append('\n');
                }

                int remaining = maxChars + 1 - builder.Length;
                if (remaining <= 0)
                {
                    break;
                }

                builder.Append(range.GetText(remaining));
                if (builder.Length > maxChars)
                {
                    break;
                }
            }

            string text = builder.ToString().Replace("\uFFFC", "", StringComparison.Ordinal);
            return string.IsNullOrWhiteSpace(text) ? null : text;
        }
        catch (Exception ex) when (IsExpectedUiaException(ex))
        {
            return null;
        }
    }

    private static bool IsExpectedUiaException(Exception ex) => ex is
        ElementNotAvailableException
        or InvalidOperationException
        or COMException
        or UnauthorizedAccessException;
}
