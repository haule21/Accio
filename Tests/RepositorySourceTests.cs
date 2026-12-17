using Accio.Services.Core;
using Xunit;

namespace Accio.Tests
{
    public class RepositorySourceTests
    {
        [Fact]
        public void PlainGitHubUrl_ParsesWithoutBranchOrSubPath()
        {
            var s = RepositorySource.TryParse("https://github.com/haule21/Accio.git");
            Assert.NotNull(s);
            Assert.Equal(RepositoryHostKind.GitHub, s!.Kind);
            Assert.Equal("haule21/Accio", s.ProjectPath);
            Assert.Null(s.Branch);
            Assert.Null(s.SubPath);
        }

        [Fact]
        public void GitHubTreeUrl_ExtractsBranchAndSubPath()
        {
            var s = RepositorySource.TryParse("https://github.com/haule21/Accio/tree/main/Samples/QueryRoot/");
            Assert.NotNull(s);
            Assert.Equal("haule21/Accio", s!.ProjectPath);
            Assert.Equal("main", s.Branch);
            Assert.Equal("Samples/QueryRoot", s.SubPath);
        }

        [Fact]
        public void GitLabTreeUrl_ExtractsBranchAndSubPath()
        {
            var s = RepositorySource.TryParse("https://gitlab.example.com/group/sub/repo/-/tree/dev/queries");
            Assert.NotNull(s);
            Assert.Equal(RepositoryHostKind.GitLab, s!.Kind);
            Assert.Equal("gitlab.example.com", s.Host);
            Assert.Equal("group/sub/repo", s.ProjectPath);
            Assert.Equal("dev", s.Branch);
            Assert.Equal("queries", s.SubPath);
        }

        [Fact]
        public void SshUrl_IsAccepted()
        {
            var s = RepositorySource.TryParse("git@github.com:owner/repo.git");
            Assert.NotNull(s);
            Assert.Equal(RepositoryHostKind.GitHub, s!.Kind);
            Assert.Equal("owner/repo", s.ProjectPath);
        }

        [Fact]
        public void BuildWebUrl_RoundTripsKoreanPath()
        {
            var s = RepositorySource.TryParse("https://github.com/haule21/Accio")!;
            var url = s.BuildWebUrl("main", "Samples/QueryRoot/MSSQL/조회/사용자목록.sql");
            var back = RepositorySource.TryParse(url)!;
            Assert.Equal("main", back.Branch);
            Assert.Equal("Samples/QueryRoot/MSSQL/조회/사용자목록.sql", back.SubPath);
        }

        [Theory]
        [InlineData(@"C:\queries", false)]
        [InlineData(@"\\server\share\queries", false)]
        [InlineData("https://github.com/o/r", true)]
        [InlineData("git@gitlab.com:g/r.git", true)]
        public void IsRemote_DistinguishesPathsFromUrls(string input, bool expected)
        {
            Assert.Equal(expected, RepositorySource.IsRemote(input));
        }

        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData(@"C:\queries")]
        [InlineData("https://github.com/onlyowner")]
        public void InvalidInput_ReturnsNull(string input)
        {
            Assert.Null(RepositorySource.TryParse(input));
        }
    }
}
