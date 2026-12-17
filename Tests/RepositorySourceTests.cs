using Accio.Services.OsGit;
using Xunit;

namespace Accio.Tests
{
    public class RepositorySourceTests
    {
        [Fact]
        public void PlainGitHubUrl_ParsesWithoutBranchOrSubPath()
        {
            var s = RepositorySource.TryParse("https://github.com/haule21/Accio");
            Assert.NotNull(s);
            Assert.Equal("https://github.com/haule21/Accio.git", s!.CloneUrl);
            Assert.Null(s.Branch);
            Assert.Null(s.SubPath);
            Assert.Equal("github.com_haule21_Accio", s.LocalName);
        }

        [Fact]
        public void GitHubTreeUrl_ExtractsBranchAndSubPath()
        {
            var s = RepositorySource.TryParse("https://github.com/haule21/Accio/tree/main/Samples/QueryRoot/");
            Assert.NotNull(s);
            Assert.Equal("https://github.com/haule21/Accio.git", s!.CloneUrl);
            Assert.Equal("main", s.Branch);
            Assert.Equal("Samples/QueryRoot", s.SubPath);
        }

        [Fact]
        public void GitLabTreeUrl_ExtractsBranchAndSubPath()
        {
            var s = RepositorySource.TryParse("https://gitlab.com/group/sub/repo/-/tree/dev/queries");
            Assert.NotNull(s);
            Assert.Equal("https://gitlab.com/group/sub/repo.git", s!.CloneUrl);
            Assert.Equal("dev", s.Branch);
            Assert.Equal("queries", s.SubPath);
        }

        [Fact]
        public void SshUrl_IsAccepted()
        {
            var s = RepositorySource.TryParse("git@github.com:owner/repo.git");
            Assert.NotNull(s);
            Assert.Equal("git@github.com:owner/repo.git", s!.CloneUrl);
            Assert.Equal("github.com_owner_repo", s.LocalName);
        }

        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData(@"C:\queries")]
        [InlineData("not a url")]
        public void InvalidInput_ReturnsNull(string input)
        {
            Assert.Null(RepositorySource.TryParse(input));
        }
    }
}
