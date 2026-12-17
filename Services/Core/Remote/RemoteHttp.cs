using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;

namespace Accio.Services.Core;

/// <summary>원격 공급자들이 함께 쓰는 동기 HTTP 도우미.</summary>
internal static class RemoteHttp
{
    public static readonly HttpClient Client = CreateClient();

    /// <summary>
    /// GET 요청. <paramref name="getToken"/>이 있으면 Bearer 토큰을 붙이고, 401이면 토큰을 새로 받아 한 번 재시도한다.
    /// </summary>
    public static byte[] GetBytes(string url, string hostLabel, Func<bool, string>? getToken = null,
        Action<HttpRequestMessage>? configure = null, Func<HttpStatusCode, string?>? describeError = null)
    {
        using var response = Send(url, hostLabel, getToken, configure, describeError);
        return ReadBytes(response);
    }

    public static JsonDocument GetJson(string url, string hostLabel, Func<bool, string>? getToken = null,
        Action<HttpRequestMessage>? configure = null, Func<HttpStatusCode, string?>? describeError = null)
        => JsonDocument.Parse(GetBytes(url, hostLabel, getToken, configure, describeError));

    public static HttpResponseMessage Send(string url, string hostLabel, Func<bool, string>? getToken = null,
        Action<HttpRequestMessage>? configure = null, Func<HttpStatusCode, string?>? describeError = null)
    {
        for (var attempt = 0; ; attempt++)
        {
            var request = new HttpRequestMessage(HttpMethod.Get, url);
            if (getToken is not null)
            {
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", getToken(attempt > 0));
            }
            configure?.Invoke(request);

            HttpResponseMessage response;
            try
            {
                response = Client.Send(request);
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
            {
                throw new InvalidOperationException($"{hostLabel}에 연결할 수 없습니다: {ex.Message}", ex);
            }

            if (response.IsSuccessStatusCode)
            {
                return response;
            }

            var status = response.StatusCode;
            response.Dispose();

            if (status == HttpStatusCode.Unauthorized && getToken is not null && attempt == 0)
            {
                continue; // 토큰 만료 등: 새 토큰으로 재시도
            }

            throw new InvalidOperationException(describeError?.Invoke(status) ?? status switch
            {
                HttpStatusCode.NotFound => $"{hostLabel}: 항목을 찾을 수 없습니다. 주소를 확인해 주세요.",
                HttpStatusCode.Unauthorized => $"{hostLabel}: 인증이 필요합니다.",
                HttpStatusCode.Forbidden => $"{hostLabel}: 접근 권한이 없습니다. 이 항목에 접근 가능한 계정으로 로그인했는지 확인해 주세요.",
                HttpStatusCode.TooManyRequests => $"{hostLabel}: 요청 한도를 초과했습니다. 잠시 후 다시 시도해 주세요.",
                _ => $"{hostLabel} 요청 실패: HTTP {(int)status}",
            });
        }
    }

    public static byte[] ReadBytes(HttpResponseMessage response)
    {
        using var stream = response.Content.ReadAsStream();
        using var ms = new MemoryStream();
        stream.CopyTo(ms);
        return ms.ToArray();
    }

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(60) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("Accio");
        return client;
    }
}
