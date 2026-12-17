using System.Net;
using System.Net.Http;

namespace Accio.Services.Core;

/// <summary>원격 요청 실패 (HTTP 상태 코드 포함).</summary>
public sealed class RemoteHttpException : InvalidOperationException
{
    public HttpStatusCode Status { get; }

    public RemoteHttpException(HttpStatusCode status, string message) : base(message)
    {
        Status = status;
    }
}

/// <summary>원격 공급자가 쓰는 동기 HTTP 도우미.</summary>
internal static class RemoteHttp
{
    public static readonly HttpClient Client = CreateClient();

    public static HttpResponseMessage Send(string url, string hostLabel,
        Action<HttpRequestMessage>? configure = null, Func<HttpStatusCode, string?>? describeError = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, url);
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
        throw new RemoteHttpException(status, describeError?.Invoke(status) ?? $"{hostLabel} 요청 실패: HTTP {(int)status}");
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
