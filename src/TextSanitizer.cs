using System.Text;

internal enum TypingSpeed { Fast, Standard, Slow }

internal static class TextSanitizer
{
    internal const int FastTypingInterval = 20;
    internal const int StandardTypingInterval = 55;
    internal const int SlowTypingInterval = 110;
    internal const int MaxClipboardTextLength = 65536;
    internal const int MaxCliFileBytes = 1048576;

    internal static int GetTypingInterval(TypingSpeed speed)
    {
        switch (speed)
        {
            case TypingSpeed.Fast: return FastTypingInterval;
            case TypingSpeed.Slow: return SlowTypingInterval;
            default: return StandardTypingInterval;
        }
    }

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
            if (IsBlockedControl(value)) continue;
            if (char.IsHighSurrogate(value))
            {
                if (i + 1 < text.Length && char.IsSurrogatePair(value, text[i + 1]))
                {
                    result.Append(value);
                    result.Append(text[++i]);
                }
                continue;
            }
            if (!char.IsLowSurrogate(value)) result.Append(value);
        }
        return result.ToString();
    }

    internal static string TrimTrailingLineBreaks(string text)
    {
        if (string.IsNullOrEmpty(text)) return string.Empty;
        int end = text.Length;
        while (end > 0 && text[end - 1] == '\n') end--;
        return text.Substring(0, end);
    }

    internal static string SanitizeForClipboard(string text)
    {
        return TrimTrailingLineBreaks(StripControlAndInvalidSurrogates(NormalizeLineEndings(text)));
    }

    internal static bool ContainsMultilineOrTab(string sanitizedText)
    {
        if (string.IsNullOrEmpty(sanitizedText)) return false;
        return sanitizedText.IndexOf('\n') >= 0 || sanitizedText.IndexOf('\t') >= 0;
    }

    private static bool IsBlockedControl(char value)
    {
        // Strip ASCII C0 controls (except \t, \n, \r), DEL, and Unicode Bidi overrides/isolates.
        if (value <= 0x08 || value == 0x0B || value == 0x0C || (value >= 0x0E && value <= 0x1F) || value == 0x7F)
            return true;
        if (value == '\u200E' || value == '\u200F')
            return true;
        if ((value >= '\u202A' && value <= '\u202E') || (value >= '\u2066' && value <= '\u2069'))
            return true;
        return false;
    }
}
