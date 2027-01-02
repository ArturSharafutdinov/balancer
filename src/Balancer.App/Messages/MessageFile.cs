using System.IO;
using System.Text;

namespace Balancer.App.Messages;

/// <summary>Reads and writes text files with messages.</summary>
public static class MessageFile
{
    private const int MaxSize = 1024 * 1024;
    private static readonly UTF8Encoding s_strictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    /// <summary>Returns the text of a file, or null if it cannot be read or is not a text.</summary>
    /// <param name="path">The file.</param>
    /// <param name="legacy">The encoding of files without Unicode. By default, the one of this Windows, as in old versions of Notepad.</param>
    public static string? Read(string path, Encoding? legacy = null)
    {
        try
        {
            if (new FileInfo(path).Length > MaxSize)
            {
                return null;
            }

            byte[] content = File.ReadAllBytes(path);
            string text;
            try
            {
                text = Decode(content, s_strictUtf8);
            }
            catch (DecoderFallbackException)
            {
                text = Decode(content, legacy ?? CodePagesEncodingProvider.Instance.GetEncoding(0) ?? Encoding.UTF8);
            }

            return text.Contains('\0', StringComparison.Ordinal) ? null : text;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>Returns false if the file cannot be written.</summary>
    public static bool Write(string path, string text)
    {
        try
        {
            File.WriteAllText(path, text, s_strictUtf8);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private static string Decode(byte[] content, Encoding encoding)
    {
        // A mark at the beginning of the file has the last word.
        using StreamReader reader = new(new MemoryStream(content), encoding, detectEncodingFromByteOrderMarks: true);
        return reader.ReadToEnd();
    }
}
