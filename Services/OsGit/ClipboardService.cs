using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Accio.Services.Core;

namespace Accio.Services.OsGit;

public class ClipboardService
{
    private const string HeaderLine = "-- ==========================================";

    public string BuildCombinedQuery(IEnumerable<string> fullPaths, string rootPath)
    {
        var paths = fullPaths?.ToList() ?? new List<string>();
        if (paths.Count == 0)
        {
            return string.Empty;
        }

        if (paths.Count == 1)
        {
            return ReadFileText(paths[0]);
        }

        var sb = new StringBuilder();
        for (var i = 0; i < paths.Count; i++)
        {
            var fullPath = paths[i];
            var relativePath = GetRelativePath(rootPath, fullPath);
            var content = ReadFileText(fullPath);

            sb.Append(HeaderLine).Append('\n');
            sb.Append("-- [").Append(relativePath).Append(']').Append('\n');
            sb.Append(HeaderLine).Append('\n');
            sb.Append(content);

            if (i < paths.Count - 1)
            {
                if (!content.EndsWith("\n") && !content.EndsWith("\r"))
                {
                    sb.Append('\n');
                }
                sb.Append('\n');
            }
        }

        return sb.ToString();
    }

    public void CopyToClipboard(string text)
    {
        if (text is null)
        {
            text = string.Empty;
        }

        if (Thread.CurrentThread.GetApartmentState() == ApartmentState.STA)
        {
            Clipboard.SetText(text, TextDataFormat.UnicodeText);
            return;
        }

        var thread = new Thread(() => Clipboard.SetText(text, TextDataFormat.UnicodeText));
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
    }

    private static string ReadFileText(string fullPath)
    {
        var bytes = QueryContent.ReadAllBytes(fullPath);
        var encoding = DetectEncoding(bytes);
        return encoding.GetString(bytes).TrimStart('\uFEFF');
    }

    private static Encoding DetectEncoding(byte[] bytes)
    {
        if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
        {
            return Encoding.UTF8;
        }

        if (bytes.Length >= 2 && bytes[0] == 0xFF && bytes[1] == 0xFE)
        {
            return Encoding.Unicode;
        }

        if (bytes.Length >= 2 && bytes[0] == 0xFE && bytes[1] == 0xFF)
        {
            return Encoding.BigEndianUnicode;
        }

        try
        {
            var utf8Strict = new UTF8Encoding(false, true);
            utf8Strict.GetString(bytes);
            return Encoding.UTF8;
        }
        catch (DecoderFallbackException)
        {
            return Encoding.GetEncoding(949);
        }
    }

    private static string GetRelativePath(string rootPath, string fullPath)
    {
        if (QueryContent.IsRemote(fullPath))
        {
            return RemoteSources.TryGetRelativePath(fullPath) ?? fullPath;
        }

        try
        {
            var rootFull = Path.GetFullPath(rootPath);
            var targetFull = Path.GetFullPath(fullPath);
            var relative = Path.GetRelativePath(rootFull, targetFull);
            return relative.Replace('\\', '/');
        }
        catch
        {
            return fullPath;
        }
    }
}
