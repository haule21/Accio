using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Accio.Services.Core;

namespace Accio.Services.OsGit;

/// <summary>
/// 파일 내용을 원본 인코딩/줄바꿈을 보존한 채로 병합하고 클립보드에 복사하는 서비스.
/// </summary>
public class ClipboardService
{
    private const string HeaderLine = "-- ==========================================";

    /// <summary>
    /// 여러 파일을 각 파일 상단에 상대경로 주석 헤더를 붙여 하나의 텍스트로 병합한다.
    /// 각 파일은 자신의 원본 인코딩(BOM 유무 포함)으로 읽되, 병합 결과의 줄바꿈은 원본 그대로 유지한다.
    /// </summary>
    public string BuildCombinedQuery(IEnumerable<string> fullPaths, string rootPath)
    {
        var paths = fullPaths?.ToList() ?? new List<string>();
        if (paths.Count == 0)
        {
            return string.Empty;
        }

        if (paths.Count == 1)
        {
            // 단일 파일 선택 시에는 헤더 없이 원본 내용 그대로 반환한다.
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
                // 파일 간 구분을 위해 빈 줄 하나를 추가한다 (원본 줄바꿈 문자는 보존됨).
                if (!content.EndsWith("\n") && !content.EndsWith("\r"))
                {
                    sb.Append('\n');
                }
                sb.Append('\n');
            }
        }

        return sb.ToString();
    }

    /// <summary>
    /// 텍스트를 Windows 클립보드로 복사한다. UI 스레드가 아닌 경우를 대비해 STA 스레드에서 실행한다.
    /// </summary>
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
        // 인코딩 자동 감지(BOM 기준). BOM이 없으면 기본적으로 시스템 ANSI(EUC-KR 등)로 해석을 시도한다.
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
            // UTF-8로 디코딩 불가 시 한국어 환경 기본 코드페이지(EUC-KR/CP949)로 처리한다.
            return Encoding.GetEncoding(949);
        }
    }

    private static string GetRelativePath(string rootPath, string fullPath)
    {
        if (QueryContent.IsRemote(fullPath))
        {
            // 원격: 저장소 내 경로에서 루트 주소의 하위 폴더 부분을 뗀다.
            var file = RepositorySource.TryParse(fullPath)?.SubPath ?? fullPath;
            var rootSub = RepositorySource.TryParse(rootPath)?.SubPath;
            return string.IsNullOrEmpty(rootSub) || !file.StartsWith(rootSub + "/", StringComparison.Ordinal)
                ? file
                : file[(rootSub.Length + 1)..];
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
