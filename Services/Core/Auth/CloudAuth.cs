using System.Diagnostics;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Accio.Services.Core.Auth;

/// <summary>로그인에 쓸 OAuth 앱 등록 정보가 아직 설정되지 않음.</summary>
public sealed class AuthNotConfiguredException : InvalidOperationException
{
    public string ProviderKey { get; }

    public AuthNotConfiguredException(string providerKey, string message) : base(message)
    {
        ProviderKey = providerKey;
    }
}

/// <summary>OAuth 공급자 하나(Google / Microsoft)의 설정.</summary>
public sealed record OAuthProvider(
    string Key,
    string DisplayName,
    string AuthorizeEndpoint,
    string TokenEndpoint,
    string ClientId,
    string? ClientSecret,
    string Scopes,
    string LoopbackHost,
    IReadOnlyDictionary<string, string> ExtraAuthParams,
    string? AccountInfoUrl);

/// <summary>
/// Google Drive / Microsoft(OneDrive·SharePoint·Teams) 로그인.
/// OAuth 2.0 Authorization Code + PKCE, 데스크톱 앱용 루프백 리디렉트(http://127.0.0.1:포트/) 방식:
/// 기본 브라우저에서 로그인 → 로컬로 돌아온 code를 토큰으로 교환 → <see cref="TokenStore"/>에 암호화 저장 →
/// 만료되면 refresh token으로 자동 갱신한다.
/// </summary>
public static class CloudAuth
{
    public const string GoogleKey = "google";
    public const string MicrosoftKey = "microsoft";

    private static readonly TokenStore Store = new();
    private static readonly Dictionary<string, object> Locks = new()
    {
        [GoogleKey] = new object(),
        [MicrosoftKey] = new object(),
    };

    /// <summary>
    /// 필요할 때 브라우저 로그인을 띄워도 되는지. GUI 모드에서만 true (MCP 모드는 저장된 토큰만 사용).
    /// </summary>
    public static bool AllowInteractive { get; set; }

    public static TimeSpan LoginTimeout { get; set; } = TimeSpan.FromMinutes(5);

    /// <summary>로그인 창을 띄우기 직전에 발생 (UI 상태 표시용).</summary>
    public static event Action<string>? InteractiveLoginStarting;

    public static OAuthProvider GetProvider(string key, AuthSettings? settings = null)
    {
        settings ??= AuthSettings.Load();
        switch (key)
        {
            case GoogleKey:
                if (string.IsNullOrWhiteSpace(settings.GoogleClientId))
                {
                    throw new AuthNotConfiguredException(key,
                        "Google Drive를 읽으려면 먼저 📁 > 🔑 계정 연결에서 Google OAuth Client ID를 설정해 주세요.");
                }
                return new OAuthProvider(
                    GoogleKey, "Google",
                    "https://accounts.google.com/o/oauth2/v2/auth",
                    "https://oauth2.googleapis.com/token",
                    settings.GoogleClientId.Trim(),
                    string.IsNullOrWhiteSpace(settings.GoogleClientSecret) ? null : settings.GoogleClientSecret.Trim(),
                    "openid email https://www.googleapis.com/auth/drive.readonly",
                    "127.0.0.1",
                    new Dictionary<string, string> { ["access_type"] = "offline", ["prompt"] = "consent select_account" },
                    "https://openidconnect.googleapis.com/v1/userinfo");

            case MicrosoftKey:
                if (string.IsNullOrWhiteSpace(settings.MicrosoftClientId))
                {
                    throw new AuthNotConfiguredException(key,
                        "OneDrive/SharePoint/Teams 파일을 읽으려면 먼저 📁 > 🔑 계정 연결에서 Microsoft 앱(Client) ID를 설정해 주세요.");
                }
                var tenant = string.IsNullOrWhiteSpace(settings.MicrosoftTenant) ? "common" : settings.MicrosoftTenant.Trim();
                return new OAuthProvider(
                    MicrosoftKey, "Microsoft",
                    $"https://login.microsoftonline.com/{tenant}/oauth2/v2.0/authorize",
                    $"https://login.microsoftonline.com/{tenant}/oauth2/v2.0/token",
                    settings.MicrosoftClientId.Trim(),
                    null,
                    "offline_access User.Read Files.Read.All",
                    "localhost",
                    new Dictionary<string, string> { ["prompt"] = "select_account" },
                    "https://graph.microsoft.com/v1.0/me");

            default:
                throw new ArgumentException($"알 수 없는 로그인 공급자: {key}", nameof(key));
        }
    }

    public static string? GetAccount(string key) => Store.Get(key)?.Account;

    public static bool IsSignedIn(string key) => Store.Get(key) is { } t && (t.RefreshToken is not null || t.IsAccessTokenValid);

    public static void SignOut(string key) => Store.Set(key, null);

    /// <summary>
    /// 유효한 access token을 돌려준다. 저장된 토큰 → refresh → (허용 시) 브라우저 로그인 순서로 시도한다.
    /// <paramref name="forceRefresh"/>는 API가 401을 돌려줬을 때 true.
    /// </summary>
    public static string GetAccessToken(string key, bool forceRefresh = false)
    {
        lock (Locks[key])
        {
            var provider = GetProvider(key);
            var tokens = Store.Get(key);

            if (tokens is not null && tokens.IsAccessTokenValid && !forceRefresh)
            {
                return tokens.AccessToken;
            }

            if (tokens?.RefreshToken is { } refresh)
            {
                var refreshed = TryRefresh(provider, refresh, tokens.Account);
                if (refreshed is not null)
                {
                    Store.Set(key, refreshed);
                    return refreshed.AccessToken;
                }
            }

            if (!AllowInteractive)
            {
                throw new InvalidOperationException(
                    $"{provider.DisplayName} 로그인이 필요합니다. Accio 앱을 실행해 📁 > 🔑 계정 연결에서 먼저 로그인해 주세요.");
            }

            var signedIn = SignInInteractive(provider);
            Store.Set(key, signedIn);
            return signedIn.AccessToken;
        }
    }

    /// <summary>계정 연결 화면의 [로그인] 버튼: 기존 토큰과 관계없이 브라우저 로그인을 진행한다.</summary>
    public static TokenSet SignIn(string key)
    {
        lock (Locks[key])
        {
            var tokens = SignInInteractive(GetProvider(key));
            Store.Set(key, tokens);
            return tokens;
        }
    }

    // ---------------- 내부 구현 ----------------

    private static TokenSet SignInInteractive(OAuthProvider provider)
    {
        var verifier = CreateCodeVerifier();
        var challenge = CreateCodeChallenge(verifier);
        var state = Base64Url(RandomNumberGenerator.GetBytes(16));

        using var listener = new LoopbackListener();
        var redirectUri = $"http://{provider.LoopbackHost}:{listener.Port}/";

        var query = new Dictionary<string, string>
        {
            ["client_id"] = provider.ClientId,
            ["response_type"] = "code",
            ["redirect_uri"] = redirectUri,
            ["scope"] = provider.Scopes,
            ["state"] = state,
            ["code_challenge"] = challenge,
            ["code_challenge_method"] = "S256",
        };
        foreach (var (k, v) in provider.ExtraAuthParams)
        {
            query[k] = v;
        }

        var authUrl = provider.AuthorizeEndpoint + "?" + string.Join("&",
            query.Select(kv => $"{Uri.EscapeDataString(kv.Key)}={Uri.EscapeDataString(kv.Value)}"));

        InteractiveLoginStarting?.Invoke(provider.DisplayName);
        Process.Start(new ProcessStartInfo(authUrl) { UseShellExecute = true });

        var callback = listener.WaitForCallback(LoginTimeout);
        if (callback.TryGetValue("error", out var error))
        {
            callback.TryGetValue("error_description", out var desc);
            throw new InvalidOperationException($"{provider.DisplayName} 로그인 실패: {error} {desc}".Trim());
        }
        if (!callback.TryGetValue("state", out var returnedState) || returnedState != state)
        {
            throw new InvalidOperationException($"{provider.DisplayName} 로그인 실패: state 값이 일치하지 않습니다.");
        }
        if (!callback.TryGetValue("code", out var code))
        {
            throw new InvalidOperationException($"{provider.DisplayName} 로그인 실패: 인증 코드가 없습니다.");
        }

        var form = new Dictionary<string, string>
        {
            ["grant_type"] = "authorization_code",
            ["code"] = code,
            ["redirect_uri"] = redirectUri,
            ["client_id"] = provider.ClientId,
            ["code_verifier"] = verifier,
        };
        if (provider.ClientSecret is not null)
        {
            form["client_secret"] = provider.ClientSecret;
        }

        var tokens = PostToken(provider, form, previousRefreshToken: null)
                     ?? throw new InvalidOperationException($"{provider.DisplayName} 로그인 실패: 토큰을 받지 못했습니다.");
        tokens.Account = TryGetAccountName(provider, tokens.AccessToken);
        return tokens;
    }

    private static TokenSet? TryRefresh(OAuthProvider provider, string refreshToken, string? account)
    {
        var form = new Dictionary<string, string>
        {
            ["grant_type"] = "refresh_token",
            ["refresh_token"] = refreshToken,
            ["client_id"] = provider.ClientId,
        };
        if (provider.ClientSecret is not null)
        {
            form["client_secret"] = provider.ClientSecret;
        }
        if (provider.Key == MicrosoftKey)
        {
            form["scope"] = provider.Scopes;
        }

        var tokens = PostToken(provider, form, refreshToken);
        if (tokens is not null)
        {
            tokens.Account = account;
        }
        return tokens;
    }

    /// <summary>토큰 엔드포인트 호출. 실패하면 null (refresh token 만료 등 → 다시 로그인).</summary>
    private static TokenSet? PostToken(OAuthProvider provider, Dictionary<string, string> form, string? previousRefreshToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, provider.TokenEndpoint)
        {
            Content = new FormUrlEncodedContent(form),
        };

        HttpResponseMessage response;
        try
        {
            response = RemoteHttp.Client.Send(request);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            throw new InvalidOperationException($"{provider.DisplayName} 로그인 서버에 연결할 수 없습니다: {ex.Message}", ex);
        }

        using (response)
        {
            var body = RemoteHttp.ReadBytes(response);
            if (!response.IsSuccessStatusCode)
            {
                if (form["grant_type"] == "refresh_token")
                {
                    return null;
                }

                var detail = Encoding.UTF8.GetString(body);
                throw new InvalidOperationException($"{provider.DisplayName} 토큰 발급 실패 (HTTP {(int)response.StatusCode}): {detail}");
            }

            using var doc = JsonDocument.Parse(body);
            var root = doc.RootElement;
            var expiresIn = root.TryGetProperty("expires_in", out var e) && e.TryGetInt32(out var secs) ? secs : 3600;
            return new TokenSet
            {
                AccessToken = root.GetProperty("access_token").GetString() ?? string.Empty,
                RefreshToken = root.TryGetProperty("refresh_token", out var r) ? r.GetString() : previousRefreshToken,
                ExpiresAt = DateTimeOffset.UtcNow.AddSeconds(expiresIn),
            };
        }
    }

    private static string? TryGetAccountName(OAuthProvider provider, string accessToken)
    {
        if (provider.AccountInfoUrl is null)
        {
            return null;
        }

        try
        {
            using var doc = RemoteHttp.GetJson(provider.AccountInfoUrl, provider.DisplayName, _ => accessToken);
            foreach (var name in new[] { "email", "userPrincipalName", "mail", "name", "displayName" })
            {
                if (doc.RootElement.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String)
                {
                    return v.GetString();
                }
            }
        }
        catch (InvalidOperationException)
        {
            // 계정 이름은 표시용일 뿐이므로 실패해도 무시
        }
        return null;
    }

    internal static string CreateCodeVerifier() => Base64Url(RandomNumberGenerator.GetBytes(32));

    internal static string CreateCodeChallenge(string verifier) => Base64Url(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)));

    private static string Base64Url(byte[] bytes)
        => Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}

/// <summary>
/// 로그인 후 브라우저가 돌아올 로컬 주소(127.0.0.1 / ::1 의 임의 포트)를 잠깐 열어 두고
/// 첫 번째 콜백 요청의 쿼리 문자열을 받는다. (관리자 권한이 필요 없는 TcpListener 사용)
/// </summary>
internal sealed class LoopbackListener : IDisposable
{
    private readonly TcpListener _v4;
    private readonly TcpListener? _v6;

    public int Port { get; }

    public LoopbackListener()
    {
        _v4 = new TcpListener(IPAddress.Loopback, 0);
        _v4.Start();
        Port = ((IPEndPoint)_v4.LocalEndpoint).Port;

        // 브라우저가 localhost를 ::1로 해석하는 경우 대비 (실패해도 무시)
        try
        {
            _v6 = new TcpListener(IPAddress.IPv6Loopback, Port);
            _v6.Start();
        }
        catch (SocketException)
        {
            _v6 = null;
        }
    }

    public Dictionary<string, string> WaitForCallback(TimeSpan timeout)
    {
        using var cts = new CancellationTokenSource(timeout);
        try
        {
            return WaitAsync(cts.Token).GetAwaiter().GetResult();
        }
        catch (OperationCanceledException)
        {
            throw new InvalidOperationException("로그인 시간이 초과되었습니다. 다시 시도해 주세요.");
        }
    }

    private async Task<Dictionary<string, string>> WaitAsync(CancellationToken ct)
    {
        while (true)
        {
            var accepts = new List<Task<TcpClient>> { _v4.AcceptTcpClientAsync(ct).AsTask() };
            if (_v6 is not null)
            {
                accepts.Add(_v6.AcceptTcpClientAsync(ct).AsTask());
            }

            var done = await Task.WhenAny(accepts).ConfigureAwait(false);
            using var client = await done.ConfigureAwait(false);
            using var stream = client.GetStream();

            var requestLine = await ReadRequestLineAsync(stream, ct).ConfigureAwait(false);
            // 예: GET /?code=...&state=... HTTP/1.1
            var parts = requestLine.Split(' ');
            var target = parts.Length >= 2 ? parts[1] : "/";
            var q = target.IndexOf('?');
            var query = q >= 0 ? ParseQuery(target[(q + 1)..]) : new Dictionary<string, string>();

            var isCallback = query.ContainsKey("code") || query.ContainsKey("error");
            var html = isCallback
                ? "<html><head><meta charset='utf-8'><title>Accio</title></head><body style='font-family:sans-serif;padding:40px'>" +
                  (query.ContainsKey("error") ? "<h2>로그인에 실패했습니다.</h2>" : "<h2>✅ Accio 로그인 완료</h2>") +
                  "<p>이 창을 닫고 Accio로 돌아가세요.</p></body></html>"
                : "<html><body></body></html>";
            var bodyBytes = Encoding.UTF8.GetBytes(html);
            var header = $"HTTP/1.1 {(isCallback ? "200 OK" : "404 Not Found")}\r\nContent-Type: text/html; charset=utf-8\r\n" +
                         $"Content-Length: {bodyBytes.Length}\r\nConnection: close\r\n\r\n";
            await stream.WriteAsync(Encoding.ASCII.GetBytes(header), ct).ConfigureAwait(false);
            await stream.WriteAsync(bodyBytes, ct).ConfigureAwait(false);

            if (isCallback)
            {
                return query;
            }
            // favicon 등 다른 요청이면 계속 기다린다.
        }
    }

    private static async Task<string> ReadRequestLineAsync(NetworkStream stream, CancellationToken ct)
    {
        var buffer = new byte[8192];
        var total = 0;
        while (total < buffer.Length)
        {
            var n = await stream.ReadAsync(buffer.AsMemory(total), ct).ConfigureAwait(false);
            if (n == 0)
            {
                break;
            }
            total += n;
            var text = Encoding.ASCII.GetString(buffer, 0, total);
            var eol = text.IndexOf("\r\n", StringComparison.Ordinal);
            if (eol >= 0)
            {
                return text[..eol];
            }
        }
        return Encoding.ASCII.GetString(buffer, 0, total);
    }

    internal static Dictionary<string, string> ParseQuery(string query)
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var pair in query.Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var eq = pair.IndexOf('=');
            var key = Uri.UnescapeDataString((eq < 0 ? pair : pair[..eq]).Replace('+', ' '));
            var value = eq < 0 ? string.Empty : Uri.UnescapeDataString(pair[(eq + 1)..].Replace('+', ' '));
            result[key] = value;
        }
        return result;
    }

    public void Dispose()
    {
        _v4.Stop();
        _v6?.Stop();
    }
}
