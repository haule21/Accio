using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Accio.Services.Core.Auth;

/// <summary>공급자 하나의 로그인 토큰.</summary>
public sealed class TokenSet
{
    public string AccessToken { get; set; } = string.Empty;
    public string? RefreshToken { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }

    /// <summary>표시용 계정 이름 (이메일 등).</summary>
    public string? Account { get; set; }

    public bool IsAccessTokenValid => !string.IsNullOrEmpty(AccessToken) && ExpiresAt > DateTimeOffset.UtcNow.AddMinutes(1);
}

/// <summary>
/// 로그인 토큰을 %AppData%\Accio\tokens.dat 에 Windows DPAPI(현재 사용자 범위)로 암호화해 저장한다.
/// 같은 Windows 계정으로만 복호화할 수 있다.
/// </summary>
public sealed class TokenStore
{
    private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("Accio.TokenStore.v1");
    private readonly string _path;
    private readonly object _lock = new();

    public TokenStore(string? path = null)
    {
        _path = path ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Accio", "tokens.dat");
    }

    public TokenSet? Get(string providerKey)
    {
        lock (_lock)
        {
            return ReadAll().TryGetValue(providerKey, out var t) ? t : null;
        }
    }

    public void Set(string providerKey, TokenSet? tokens)
    {
        lock (_lock)
        {
            var all = ReadAll();
            if (tokens is null)
            {
                all.Remove(providerKey);
            }
            else
            {
                all[providerKey] = tokens;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
            var plain = JsonSerializer.SerializeToUtf8Bytes(all);
            var cipher = ProtectedData.Protect(plain, Entropy, DataProtectionScope.CurrentUser);
            var temp = _path + ".tmp";
            File.WriteAllBytes(temp, cipher);
            File.Move(temp, _path, overwrite: true);
        }
    }

    private Dictionary<string, TokenSet> ReadAll()
    {
        try
        {
            if (!File.Exists(_path))
            {
                return new();
            }

            var plain = ProtectedData.Unprotect(File.ReadAllBytes(_path), Entropy, DataProtectionScope.CurrentUser);
            return JsonSerializer.Deserialize<Dictionary<string, TokenSet>>(plain) ?? new();
        }
        catch (Exception ex) when (ex is IOException or CryptographicException or JsonException or UnauthorizedAccessException)
        {
            return new(); // 손상/다른 사용자 파일이면 다시 로그인
        }
    }
}
