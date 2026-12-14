using System.Text;
using System.Text.Unicode;

namespace MyNotepad.Services;

public readonly record struct DecodedFileResult(
    string Content,
    string EncodingName,
    string EolMode);

public static class EncodingService
{
    private static bool _codePagesRegistered;
    private static readonly Encoding Utf8NoBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: false);
    private static readonly Encoding Utf8Bom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: true, throwOnInvalidBytes: false);
    private static readonly Encoding Utf16LeBom = new UnicodeEncoding(bigEndian: false, byteOrderMark: true);
    private static readonly Encoding Utf16BeBom = new UnicodeEncoding(bigEndian: true, byteOrderMark: true);

    public static readonly string[] SupportedEncodings =
    [
        "UTF-8",
        "UTF-8-BOM",
        "UTF-16 LE",
        "UTF-16 BE",
        "Big5",
        "GBK",
        "Shift-JIS",
        "Windows-1252"
    ];

    public static void EnsureCodePagesRegistered()
    {
        if (_codePagesRegistered)
        {
            return;
        }

        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        _codePagesRegistered = true;
    }

    public static Encoding GetEncodingByName(string encodingName)
    {
        EnsureCodePagesRegistered();

        return encodingName switch
        {
            "UTF-8" => Utf8NoBom,
            "UTF-8-BOM" => Utf8Bom,
            "UTF-16 LE" => Utf16LeBom,
            "UTF-16 BE" => Utf16BeBom,
            "Big5" => Encoding.GetEncoding(950),
            "GBK" => Encoding.GetEncoding(936),
            "Shift-JIS" => Encoding.GetEncoding(932),
            "Windows-1252" => Encoding.GetEncoding(1252),
            _ => Utf8NoBom
        };
    }

    public static DecodedFileResult ReadFile(string filePath)
    {
        var bytes = File.ReadAllBytes(filePath);
        return DecodeBytes(bytes);
    }

    public static DecodedFileResult DecodeBytes(byte[] bytes)
    {
        EnsureCodePagesRegistered();

        if (bytes.Length == 0)
        {
            return new DecodedFileResult(string.Empty, "UTF-8", "CRLF");
        }

        string encodingName;
        string content;

        if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
        {
            encodingName = "UTF-8-BOM";
            content = Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3);
        }
        else if (bytes.Length >= 2 && bytes[0] == 0xFF && bytes[1] == 0xFE)
        {
            encodingName = "UTF-16 LE";
            content = Encoding.Unicode.GetString(bytes, 2, bytes.Length - 2);
        }
        else if (bytes.Length >= 2 && bytes[0] == 0xFE && bytes[1] == 0xFF)
        {
            encodingName = "UTF-16 BE";
            content = Encoding.BigEndianUnicode.GetString(bytes, 2, bytes.Length - 2);
        }
        else if (IsValidUtf8(bytes))
        {
            encodingName = "UTF-8";
            content = Encoding.UTF8.GetString(bytes);
        }
        else
        {
            // Fallback to Big5 (Taiwan/Traditional Chinese default) or system ANSI
            var fallbackCodePage = Encoding.Default.CodePage;
            if (fallbackCodePage == 65001)
            {
                encodingName = "Big5";
                content = Encoding.GetEncoding(950).GetString(bytes);
            }
            else
            {
                encodingName = fallbackCodePage switch
                {
                    950 => "Big5",
                    936 => "GBK",
                    932 => "Shift-JIS",
                    _ => "Windows-1252"
                };
                content = GetEncodingByName(encodingName).GetString(bytes);
            }
        }

        var eol = DetectEol(content);
        return new DecodedFileResult(content, encodingName, eol);
    }

    public static void WriteFile(string filePath, string content, string encodingName)
    {
        var encoding = GetEncodingByName(encodingName);
        var tempPath = $"{filePath}.{Guid.NewGuid():N}.tmp";
        try
        {
            using (var fs = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None, bufferSize: 65536))
            using (var writer = new StreamWriter(fs, encoding, bufferSize: 65536))
            {
                writer.Write(content);
                writer.Flush();
                fs.Flush(flushToDisk: true);
            }

            File.Move(tempPath, filePath, overwrite: true);
        }
        catch
        {
            if (File.Exists(tempPath))
            {
                try
                {
                    File.Delete(tempPath);
                }
                catch
                {
                    // Best-effort cleanup
                }
            }

            throw;
        }
    }

    public static string DetectEol(string content)
    {
        for (var i = 0; i < content.Length; i++)
        {
            if (content[i] == '\r')
            {
                if (i + 1 < content.Length && content[i + 1] == '\n')
                {
                    return "CRLF";
                }

                return "CR";
            }

            if (content[i] == '\n')
            {
                return "LF";
            }
        }

        return "CRLF";
    }

    public static string ConvertEol(string content, string targetEol)
    {
        var normalized = content.Replace("\r\n", "\n").Replace("\r", "\n");
        return targetEol switch
        {
            "CRLF" => normalized.Replace("\n", "\r\n"),
            "CR" => normalized.Replace("\n", "\r"),
            _ => normalized
        };
    }

    private static bool IsValidUtf8(ReadOnlySpan<byte> bytes) => Utf8.IsValid(bytes);
}
