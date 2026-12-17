using Accio.Services.Core;
using Xunit;

namespace Accio.Tests
{
    public class CloudLinksTests
    {
        private static readonly SyncedFolder[] Folders =
        {
            new("OneDrive · DBA - 문서", @"C:\Users\me\Contoso\DBA - 문서", "https://contoso.sharepoint.com/sites/DBA/Shared Documents/"),
            new("OneDrive · 쿼리", @"C:\Users\me\Contoso\DBA - 쿼리", "https://contoso.sharepoint.com/sites/DBA/Shared%20Documents/Team/쿼리"),
            new("OneDrive · 개인", @"C:\Users\me\OneDrive - Contoso", null),
        };

        [Fact]
        public void SharePointFolderUrl_MapsToSyncedLibrarySubfolder()
        {
            Assert.Equal(@"C:\Users\me\Contoso\DBA - 문서\Queries\MSSQL",
                CloudLinks.ResolveMicrosoftUrl("https://contoso.sharepoint.com/sites/DBA/Shared%20Documents/Queries/MSSQL", Folders));
        }

        [Fact]
        public void MostSpecificSyncedFolderWins()
        {
            Assert.Equal(@"C:\Users\me\Contoso\DBA - 쿼리\조회",
                CloudLinks.ResolveMicrosoftUrl("https://contoso.sharepoint.com/sites/DBA/Shared Documents/Team/쿼리/조회", Folders));
        }

        [Fact]
        public void LibraryViewUrl_MapsViaIdParameter()
        {
            var url = "https://contoso.sharepoint.com/sites/DBA/Shared%20Documents/Forms/AllItems.aspx?id=%2Fsites%2FDBA%2FShared%20Documents%2FQueries&viewid=1";
            Assert.Equal(@"C:\Users\me\Contoso\DBA - 문서\Queries", CloudLinks.ResolveMicrosoftUrl(url, Folders));
        }

        [Fact]
        public void TeamsFileLink_MapsViaObjectUrl()
        {
            var teams = "https://teams.microsoft.com/l/file/ABC?tenantId=t&objectUrl=" +
                        Uri.EscapeDataString("https://contoso.sharepoint.com/sites/DBA/Shared Documents/Queries") + "&baseUrl=x";
            Assert.Equal(@"C:\Users\me\Contoso\DBA - 문서\Queries", CloudLinks.ResolveMicrosoftUrl(teams, Folders));
        }

        [Fact]
        public void NotSyncedSite_ReturnsNull()
        {
            Assert.Null(CloudLinks.ResolveMicrosoftUrl("https://contoso.sharepoint.com/sites/Other/Shared Documents/X", Folders));
        }

        [Theory]
        [InlineData("https://contoso.sharepoint.com/:f:/s/DBA/EabcDEF", true)]
        [InlineData("https://1drv.ms/f/s!AbCd", true)]
        [InlineData("https://contoso.sharepoint.com/sites/DBA/Shared Documents/Queries", false)]
        public void OpaqueShareLinks_AreDetected(string url, bool expected)
        {
            Assert.Equal(expected, CloudLinks.IsOpaqueShareLink(url));
        }

        [Theory]
        [InlineData("https://contoso.sharepoint.com/sites/DBA", CloudLinkKind.Microsoft)]
        [InlineData("https://teams.microsoft.com/l/file/X", CloudLinkKind.Microsoft)]
        [InlineData("https://onedrive.live.com/?id=abc", CloudLinkKind.Microsoft)]
        [InlineData("https://drive.google.com/drive/folders/1AbC", CloudLinkKind.GoogleDrive)]
        [InlineData("https://github.com/haule21/Accio", CloudLinkKind.None)]
        [InlineData(@"D:\Queries", CloudLinkKind.None)]
        public void GetKind_ClassifiesLinks(string url, CloudLinkKind expected)
        {
            Assert.Equal(expected, CloudLinks.GetKind(url));
        }

        [Theory]
        [InlineData("https://github.com/haule21/Accio", true)]
        [InlineData("https://contoso.sharepoint.com/sites/DBA/Shared Documents", false)]
        [InlineData("https://drive.google.com/drive/folders/1AbC", false)]
        [InlineData(@"\\server\share\queries", false)]
        public void IsRemote_OnlyForGitAddresses(string url, bool expected)
        {
            Assert.Equal(expected, RemoteSources.IsRemote(url));
        }
    }
}
