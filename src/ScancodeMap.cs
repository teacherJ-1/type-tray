internal static class ScancodeMap
{
    internal const ushort LeftShiftScanCode = 0x2A;
    internal const ushort EnterScanCode = 0x1C;
    internal const ushort TabScanCode = 0x0F;

    private struct Entry
    {
        internal readonly ushort ScanCode;
        internal readonly bool Shift;

        internal Entry(ushort scanCode, bool shift)
        {
            ScanCode = scanCode;
            Shift = shift;
        }
    }

    // IBM PC Set-1 make codes for US QWERTY printable ASCII (0x20..0x7E).
    private static readonly Entry[] PrintableAscii = BuildTable();

    internal static bool TryMap(char ch, out ushort scanCode, out bool shift)
    {
        if (ch == '\n')
        {
            scanCode = EnterScanCode;
            shift = false;
            return true;
        }
        if (ch == '\t')
        {
            scanCode = TabScanCode;
            shift = false;
            return true;
        }
        if (ch >= 0x20 && ch <= 0x7E)
        {
            Entry entry = PrintableAscii[ch - 0x20];
            if (entry.ScanCode != 0)
            {
                scanCode = entry.ScanCode;
                shift = entry.Shift;
                return true;
            }
        }
        scanCode = 0;
        shift = false;
        return false;
    }

    private static Entry[] BuildTable()
    {
        var table = new Entry[0x7E - 0x20 + 1];

        Set(table, ' ', 0x39, false);

        SetPair(table, '`', '~', 0x29);
        SetPair(table, '1', '!', 0x02);
        SetPair(table, '2', '@', 0x03);
        SetPair(table, '3', '#', 0x04);
        SetPair(table, '4', '$', 0x05);
        SetPair(table, '5', '%', 0x06);
        SetPair(table, '6', '^', 0x07);
        SetPair(table, '7', '&', 0x08);
        SetPair(table, '8', '*', 0x09);
        SetPair(table, '9', '(', 0x0A);
        SetPair(table, '0', ')', 0x0B);
        SetPair(table, '-', '_', 0x0C);
        SetPair(table, '=', '+', 0x0D);

        SetPair(table, 'q', 'Q', 0x10);
        SetPair(table, 'w', 'W', 0x11);
        SetPair(table, 'e', 'E', 0x12);
        SetPair(table, 'r', 'R', 0x13);
        SetPair(table, 't', 'T', 0x14);
        SetPair(table, 'y', 'Y', 0x15);
        SetPair(table, 'u', 'U', 0x16);
        SetPair(table, 'i', 'I', 0x17);
        SetPair(table, 'o', 'O', 0x18);
        SetPair(table, 'p', 'P', 0x19);
        SetPair(table, '[', '{', 0x1A);
        SetPair(table, ']', '}', 0x1B);
        SetPair(table, '\\', '|', 0x2B);

        SetPair(table, 'a', 'A', 0x1E);
        SetPair(table, 's', 'S', 0x1F);
        SetPair(table, 'd', 'D', 0x20);
        SetPair(table, 'f', 'F', 0x21);
        SetPair(table, 'g', 'G', 0x22);
        SetPair(table, 'h', 'H', 0x23);
        SetPair(table, 'j', 'J', 0x24);
        SetPair(table, 'k', 'K', 0x25);
        SetPair(table, 'l', 'L', 0x26);
        SetPair(table, ';', ':', 0x27);
        SetPair(table, '\'', '"', 0x28);

        SetPair(table, 'z', 'Z', 0x2C);
        SetPair(table, 'x', 'X', 0x2D);
        SetPair(table, 'c', 'C', 0x2E);
        SetPair(table, 'v', 'V', 0x2F);
        SetPair(table, 'b', 'B', 0x30);
        SetPair(table, 'n', 'N', 0x31);
        SetPair(table, 'm', 'M', 0x32);
        SetPair(table, ',', '<', 0x33);
        SetPair(table, '.', '>', 0x34);
        SetPair(table, '/', '?', 0x35);

        return table;
    }

    private static void SetPair(Entry[] table, char normal, char shifted, ushort scanCode)
    {
        Set(table, normal, scanCode, false);
        Set(table, shifted, scanCode, true);
    }

    private static void Set(Entry[] table, char ch, ushort scanCode, bool shift)
    {
        table[ch - 0x20] = new Entry(scanCode, shift);
    }
}
