using System;
using System.IO;
using System.Text;

internal static class CommandLine
{
    [STAThread]
    private static int Main(string[] args)
    {
        if (args.Length == 0 || (args.Length == 1 && (args[0] == "--help" || args[0] == "-h")))
        {
            Console.WriteLine("keyboard-text open [--scancode] <UTF-8 file>   Load text in the keyboard input window.");
            Console.WriteLine("keyboard-text test [--scancode] <UTF-8 file>   Compare simulated input in the local test window.");
            Console.WriteLine("Options:");
            Console.WriteLine("  --scancode   Send US-layout hardware scancodes (KEYEVENTF_SCANCODE) for VM/KVM consoles;");
            Console.WriteLine("               non-ASCII characters fall back to KEYEVENTF_UNICODE.");
            Console.WriteLine("Test exit codes after closing the window: 0 passed, 1 failed or incomplete, 2 argument or file error.");
            return 0;
        }

        string mode;
        string path;
        bool scancodeMode;
        if (!TryParseArgs(args, out mode, out path, out scancodeMode))
            return Error("Invalid arguments. Run keyboard-text --help.");

        bool selfTest = mode == "test";
        string text;
        try
        {
            text = ReadUtf8(path);
        }
        catch (DecoderFallbackException)
        {
            return Error("Invalid file encoding. Save the file as UTF-8.");
        }
        catch (IOException)
        {
            return Error("Unable to read the file. Check the path and file availability.");
        }
        catch (UnauthorizedAccessException)
        {
            return Error("The file is inaccessible or the path is a directory.");
        }
        catch (NotSupportedException) { return Error("Unsupported file path."); }
        catch (System.Security.SecurityException) { return Error("File access was denied."); }
        catch (OutOfMemoryException) { return Error("Insufficient memory to read the file."); }
        catch (ArgumentException)
        {
            return Error("Invalid file path.");
        }

        if (text.IndexOf('\0') >= 0)
            return Error("The file contains NUL characters. Use a UTF-8 text file.");
        if (selfTest && text.Length == 0)
            return Error("The test requires a nonempty text file.");

        int result = Program.Run(text, selfTest, scancodeMode);
        if (selfTest)
            Console.WriteLine(result == 0 ? "PASS: input matches the source." : "FAIL: input differed or the test did not finish.");
        return result;
    }

    internal static bool TryParseArgs(string[] args, out string mode, out string path, out bool scancodeMode)
    {
        mode = null;
        path = null;
        scancodeMode = false;
        if (args == null || args.Length < 2 || args.Length > 3) return false;
        if (args[0] != "open" && args[0] != "test") return false;
        mode = args[0];

        for (int i = 1; i < args.Length; i++)
        {
            string arg = args[i];
            if (arg == "--scancode")
            {
                if (scancodeMode) return false;
                scancodeMode = true;
            }
            else if (arg.StartsWith("-", StringComparison.Ordinal))
            {
                return false;
            }
            else
            {
                if (path != null) return false;
                path = arg;
            }
        }
        return !string.IsNullOrEmpty(path);
    }

    private static string ReadUtf8(string path)
    {
        var info = new FileInfo(path);
        if (info.Length > TextSanitizer.MaxCliFileBytes) throw new IOException("File exceeds 1 MiB.");
        byte[] bytes = File.ReadAllBytes(path);
        bool hasBom = bytes.Length >= 3 && bytes[0] == 0xef && bytes[1] == 0xbb && bytes[2] == 0xbf;
        int start = hasBom ? 3 : 0;
        return new UTF8Encoding(false, true).GetString(bytes, start, bytes.Length - start);
    }

    private static int Error(string message)
    {
        Console.Error.WriteLine(message);
        return 2;
    }
}
