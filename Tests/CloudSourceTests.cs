using System.Net.Http;
using Accio.Services.Core;
using Accio.Services.Core.Auth;
using Xunit;

namespace Accio.Tests
{
    public class CloudSourceTests
    {
        [Theory]
        [InlineData("https://drive.google.com/drive/folders/1AbCdEfGhIjKlMnOpQrStUv?usp=sharing", "1AbCdEfGhIjKlMnOpQrStUv")]
        [InlineData("https://drive.google.com/drive/u/0/folders/1AbCdEfGhIjKlMnOpQrStUv", "1AbCdEfGhIjKlMnOpQrStUv")]
        [InlineData("https://drive.google.com/file/d/1XyZ0123456789abcdef/view", "1XyZ0123456789abcdef")]
        [InlineData("https://drive.google.com/open?id=1XyZ0123456789abcdef", "1XyZ0123456789abcdef")]
        public void GoogleDrive_ExtractsId(string url, string expected)
        {
            Assert.Equal(expected, GoogleDriveProvider.TryGetId(url));
        }

        [Fact]
        public void Graph_EncodeShareId_MatchesMicrosoftDocsExample()
        {
            // https://learn.microsoft.com/graph/api/shares-get (Encoding sharing URLs)
            Assert.Equal(
                "u!aHR0cHM6Ly9vbmVkcml2ZS5saXZlLmNvbS9yZWRpcj9yZXNpZD0xMjMxMjQ0MTkzOTEyITEyJmF1dGhLZXk9MTIwMTkxOSExMjkyMSEx",
                MicrosoftDriveProvider.EncodeShareId("https://onedrive.live.com/redir?resid=1231244193912!12&authKey=1201919!12921!1"));
        }

        [Fact]
        public void Teams_FileLink_UsesObjectUrl()
        {
            var teams = "https://teams.microsoft.com/l/file/ABC?tenantId=t&fileType=sql&objectUrl=" +
                        Uri.EscapeDataString("https://contoso.sharepoint.com/sites/DBA/Shared Documents/Queries/a.sql") + "&baseUrl=x";
            Assert.Equal("https://contoso.sharepoint.com/sites/DBA/Shared Documents/Queries/a.sql",
                MicrosoftDriveProvider.NormalizeShareUrl(teams));
        }

        [Fact]
        public void Teams_ChannelLinkWithoutObjectUrl_GivesGuidance()
        {
            var ex = Assert.Throws<InvalidOperationException>(() =>
                MicrosoftDriveProvider.NormalizeShareUrl("https://teams.microsoft.com/l/channel/19%3Aabc/General?groupId=g"));
            Assert.Contains("링크 복사", ex.Message);
        }

        [Fact]
        public void SharePoint_AllItemsView_ResolvesFolderUrl()
        {
            var url = "https://contoso.sharepoint.com/sites/DBA/Shared%20Documents/Forms/AllItems.aspx?id=%2Fsites%2FDBA%2FShared%20Documents%2FQueries&viewid=1";
            Assert.Equal("https://contoso.sharepoint.com/sites/DBA/Shared Documents/Queries",
                MicrosoftDriveProvider.NormalizeShareUrl(url));
        }

        [Theory]
        [InlineData("https://drive.google.com/drive/folders/1AbCdEfGhIjKlMnOpQrStUv", typeof(GoogleDriveProvider))]
        [InlineData("https://contoso.sharepoint.com/:f:/s/DBA/EabcDEF", typeof(MicrosoftDriveProvider))]
        [InlineData("https://1drv.ms/f/s!AbCdEf", typeof(MicrosoftDriveProvider))]
        [InlineData("https://teams.microsoft.com/l/file/X?objectUrl=a", typeof(MicrosoftDriveProvider))]
        [InlineData("https://graph.microsoft.com/v1.0/drives/b!x/items/01ABC", typeof(MicrosoftDriveProvider))]
        [InlineData("https://github.com/haule21/Accio/tree/main/Samples", typeof(GitRepositoryProvider))]
        [InlineData("https://gitlab.example.com/g/r", typeof(GitRepositoryProvider))]
        public void RemoteSources_RoutesToProvider(string url, Type expected)
        {
            Assert.IsType(expected, RemoteSources.FindProvider(url));
        }

        [Fact]
        public void Pkce_ChallengeIsBase64UrlSha256OfVerifier()
        {
            // 기대값은 Python(hashlib.sha256 + urlsafe_b64encode, '=' 제거)으로 별도 계산
            Assert.Equal("JoSXvxErZXZka-Vm2Wy7hbLbOiRbjIavmjgy9D_kybs",
                CloudAuth.CreateCodeChallenge("dBjftJeZ4CVP-mJ92K1qUvYcqk9g0V9hR1zyhOpwyGE"));
        }

        [Fact]
        public void GetProvider_WithoutClientId_ThrowsNotConfigured()
        {
            var ex = Assert.Throws<AuthNotConfiguredException>(() => CloudAuth.GetProvider(CloudAuth.MicrosoftKey, new AuthSettings()));
            Assert.Equal(CloudAuth.MicrosoftKey, ex.ProviderKey);
        }

        [Fact]
        public void LoopbackListener_CapturesCodeAndIgnoresFavicon()
        {
            using var listener = new LoopbackListener();
            var port = listener.Port;
            var browser = Task.Run(async () =>
            {
                using var http = new HttpClient();
                await http.GetAsync($"http://127.0.0.1:{port}/favicon.ico");
                var page = await http.GetStringAsync($"http://localhost:{port}/?code=4%2F0abc&state=xyz&scope=a+b");
                Assert.Contains("로그인 완료", page);
            });

            var result = listener.WaitForCallback(TimeSpan.FromSeconds(20));
            browser.GetAwaiter().GetResult();
            Assert.Equal("4/0abc", result["code"]);
            Assert.Equal("xyz", result["state"]);
            Assert.Equal("a b", result["scope"]);
        }

        [Fact]
        public void TokenStore_RoundTripsEncrypted()
        {
            var path = Path.Combine(Path.GetTempPath(), "AccioTokens_" + Guid.NewGuid().ToString("N") + ".dat");
            try
            {
                var store = new TokenStore(path);
                store.Set("google", new TokenSet { AccessToken = "secret-access", RefreshToken = "secret-refresh", ExpiresAt = DateTimeOffset.UtcNow.AddHours(1), Account = "a@b.c" });

                Assert.DoesNotContain("secret-refresh", File.ReadAllText(path)); // 평문 저장 아님
                var loaded = new TokenStore(path).Get("google");
                Assert.NotNull(loaded);
                Assert.Equal("secret-refresh", loaded!.RefreshToken);
                Assert.True(loaded.IsAccessTokenValid);

                store.Set("google", null);
                Assert.Null(new TokenStore(path).Get("google"));
            }
            finally
            {
                File.Delete(path);
            }
        }
    }
}
