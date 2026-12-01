namespace SelectTrans;

/// <summary>
/// 取词前把剪贴板内容复制一份到自己进程，避免原数据对象的延迟渲染失效。
/// 只保留常见安全类型，复杂 COM 格式会退化为仅恢复文本。
/// </summary>
internal sealed class ClipboardSnapshot
{
    private readonly List<KeyValuePair<string, object>> _items = new();

    public string Text { get; private set; } = "";

    public static ClipboardSnapshot Capture()
    {
        var snapshot = new ClipboardSnapshot();
        try
        {
            IDataObject? data = Clipboard.GetDataObject();
            if (data is not null)
            {
                foreach (string format in data.GetFormats(autoConvert: false))
                {
                    try
                    {
                        object? value = data.GetData(format, autoConvert: false);
                        object? copy = CloneValue(value);
                        if (copy is not null)
                        {
                            snapshot._items.Add(new KeyValuePair<string, object>(format, copy));
                        }
                    }
                    catch
                    {
                        // 单个格式失败不影响其他格式
                    }
                }
            }

            if (Clipboard.ContainsText())
            {
                snapshot.Text = Clipboard.GetText();
            }
        }
        catch (Exception ex)
        {
            Log.Error("抓取剪贴板快照失败", ex);
        }

        return snapshot;
    }

    public void Restore()
    {
        if (_items.Count == 0)
        {
            if (!string.IsNullOrEmpty(Text))
            {
                TrySetText();
            }

            return;
        }

        try
        {
            var data = new DataObject();
            foreach ((string format, object value) in _items)
            {
                try
                {
                    data.SetData(format, autoConvert: false, value);
                }
                catch
                {
                    // 跳过无法写回的格式
                }
            }

            if (!string.IsNullOrEmpty(Text) && !data.GetFormats(autoConvert: false).Contains(DataFormats.UnicodeText))
            {
                try
                {
                    data.SetData(DataFormats.UnicodeText, autoConvert: false, Text);
                }
                catch
                {
                    // 忽略
                }
            }

            Clipboard.SetDataObject(data, copy: true);
        }
        catch (Exception ex)
        {
            Log.Error("恢复剪贴板快照失败", ex);
            TrySetText();
        }
    }

    private void TrySetText()
    {
        try
        {
            Clipboard.SetText(Text);
        }
        catch (Exception ex)
        {
            Log.Error("恢复剪贴板文本失败", ex);
        }
    }

    private static object? CloneValue(object? value) => value switch
    {
        null => null,
        string text => text,
        string[] files => files.ToArray(),
        byte[] bytes => bytes.ToArray(),
        MemoryStream stream => new MemoryStream(stream.ToArray()),
        Bitmap bitmap => new Bitmap(bitmap),
        Image image => new Bitmap(image),
        _ => null
    };
}
