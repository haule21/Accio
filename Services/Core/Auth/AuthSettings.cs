using System.Text.Json;

namespace Accio.Services.Core.Auth;

/// <summary>
/// 클라우드 드라이브 로그인에 쓰는 OAuth 앱 등록 정보.
/// %AppData%\Accio\auth.json 에 저장한다 (토큰은 별도 파일에 암호화 저장, <see cref="TokenStore"/> 참고).
/// 환경변수 ACCIO_GOOGLE_CLIENT_ID / ACCIO_GOOGLE_CLIENT_SECRET / ACCIO_MS_CLIENT_ID / ACCIO_MS_TENANT 가 있으면 우선한다.
/// </summary>
public sealed class AuthSettings
{
    public string? GoogleClientId { get; set; }

    /// <summary>Google "데스크톱 앱" 클라이언트의 secret (Google 정책상 데스크톱 앱에서는 비밀로 취급되지 않음).</summary>
    public string? GoogleClientSecret { get; set; }

    public string? MicrosoftClientId { get; set; }

    /// <summary>common(회사+개인 계정), organizations, 또는 회사 테넌트 ID/도메인.</summary>
    public string? MicrosoftTenant { get; set; }

    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public static string DefaultPath { get; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Accio", "auth.json");

    public static AuthSettings Load(string? path = null)
    {
        path ??= DefaultPath;
        AuthSettings settings;
        try
        {
            settings = File.Exists(path)
                ? JsonSerializer.Deserialize<AuthSettings>(File.ReadAllText(path), JsonOptions) ?? new AuthSettings()
                : new AuthSettings();
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            settings = new AuthSettings();
        }

        settings.GoogleClientId = Env("ACCIO_GOOGLE_CLIENT_ID") ?? settings.GoogleClientId;
        settings.GoogleClientSecret = Env("ACCIO_GOOGLE_CLIENT_SECRET") ?? settings.GoogleClientSecret;
        settings.MicrosoftClientId = Env("ACCIO_MS_CLIENT_ID") ?? settings.MicrosoftClientId;
        settings.MicrosoftTenant = Env("ACCIO_MS_TENANT") ?? settings.MicrosoftTenant;
        return settings;
    }

    public void Save(string? path = null)
    {
        path ??= DefaultPath;
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, JsonSerializer.Serialize(this, JsonOptions));
    }

    private static string? Env(string name)
    {
        var v = Environment.GetEnvironmentVariable(name);
        return string.IsNullOrWhiteSpace(v) ? null : v.Trim();
    }
}
