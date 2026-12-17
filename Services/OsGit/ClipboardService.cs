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

    public string BuildCombinedQuery(IEnumerable<string> fullPaths, string rootPath, bool withSeparators = true)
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
            var content = ReadFileText(fullPath);

            if (withSeparators)
            {
                var relativePath = GetRelativePath(rootPath, fullPath);
                sb.Append(HeaderLine).Append('\n');
                sb.Append("-- [").Append(relativePath).Append(']').Append('\n');
                sb.Append(HeaderLine).Append('\n');
            }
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
        return TextEncodings.Decode(bytes).TrimStart('\uFEFF');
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
