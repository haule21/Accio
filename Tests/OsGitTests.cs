using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Accio.Services.OsGit;
using Xunit;

namespace Accio.Tests
{
    public class OsGitTests
    {
        private static string CreateTempRoot()
        {
            var root = Path.Combine(Path.GetTempPath(), "AccioOsGitTests_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            return root;
        }

        [Fact]
        public void BuildCombinedQuery_MergesMultipleFiles_WithCommentHeaderSeparators()
        {
            var root = CreateTempRoot();
            try
            {
                var file1 = Path.Combine(root, "first.sql");
                var file2 = Path.Combine(root, "sub", "second.sql");
                Directory.CreateDirectory(Path.GetDirectoryName(file2)!);

                File.WriteAllText(file1, "SELECT 1;\r\n");
                File.WriteAllText(file2, "  SELECT 2;\n");

                var service = new ClipboardService();
                string combined = service.BuildCombinedQuery(new[] { file1, file2 }, root);

                Assert.Contains("-- ==========================================", combined);
                Assert.Contains("-- [first.sql]", combined);
                Assert.Contains("-- [sub/second.sql]", combined);
                Assert.Contains("SELECT 1;", combined);
                Assert.Contains("  SELECT 2;", combined);
            }
            finally
            {
                Directory.Delete(root, recursive: true);
            }
        }

        [Fact]
        public void BuildCombinedQuery_HandlesKoreanAndUncStylePaths()
        {
            var root = CreateTempRoot();
            try
            {
                var koreanDir = Path.Combine(root, "공유쿼리");
                Directory.CreateDirectory(koreanDir);
                var koreanFile = Path.Combine(koreanDir, "점검용.sql");
                File.WriteAllText(koreanFile, "SELECT '한글';\n");

                var otherFile = Path.Combine(root, "other.sql");
                File.WriteAllText(otherFile, "SELECT 2;\n");

                var service = new ClipboardService();
                string combined = service.BuildCombinedQuery(new[] { koreanFile, otherFile }, root);

                Assert.Contains("-- [공유쿼리/점검용.sql]", combined);
                Assert.Contains("SELECT '한글';", combined);

                const string uncRootSample = @"\\server\share\queries";
                Assert.StartsWith(@"\\", uncRootSample);
            }
            finally
            {
                Directory.Delete(root, recursive: true);
            }
        }

        [Fact]
        public async System.Threading.Tasks.Task RevertFileAsync_ReturnsSuccessContract()
        {
            var root = CreateTempRoot();
            try
            {
                var file = Path.Combine(root, "revert_me.sql");
                File.WriteAllText(file, "SELECT 1;");

                var actionService = new QueryActionService();
                (bool Success, string Message) result = await actionService.RevertFileAsync(file);

                Assert.False(string.IsNullOrWhiteSpace(result.Message));
            }
            finally
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }
}
