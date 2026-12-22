using System.Text;

internal static class TextSanitizer
{
    internal const int StandardTypingInterval = 55;
    internal const int MaxClipboardTextLength = 65536;
    internal const int MaxCliFileBytes = 1048576;

    internal static string NormalizeLineEndings(string text)
    {
        return (text ?? string.Empty).Replace("\r\n", "\n").Replace('\r', '\n');
    }

    internal static string StripControlAndInvalidSurrogates(string text)
    {
        if (string.IsNullOrEmpty(text)) return string.Empty;
        var result = new StringBuilder(text.Length);
        for (int i = 0; i < text.Length; i++)
        {
            char value = text[i];
            if (value == '\0') continue;
            if (char.IsHighSurrogate(value))
            {
                if (i + 1 < text.Length && char.IsSurrogatePair(value, text[i + 1]))
                { result.Append(value); result.Append(text[++i]); }
                continue;
            }
            if (!char.IsLowSurrogate(value)) result.Append(value);
        }
        return result.ToString();
    }

    internal static string TrimTrailingLineBreaks(string text)
    {
        int end = text.Length;
        while (end > 0 && text[end - 1] == '\n') end--;
        return text.Substring(0, end);
    }

    internal static bool RequiresPasteMode(string text)
    {
        string normalized = TrimTrailingLineBreaks(NormalizeLineEndings(text));
        return normalized.IndexOf('\n') >= 0 || normalized.IndexOf('\t') >= 0;
    }
}
