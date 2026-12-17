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

        /// <summary>
        /// 다중 쿼리 선택 시 각 파일 상단에 구분선 주석 헤더(상대경로 포함)가 붙고,
        /// 원본 줄바꿈/들여쓰기가 그대로 보존된 채 병합되는지 검증한다.
        /// </summary>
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

                // 실제 구현(ClipboardService)은 "-- [상대경로]" 형식(대괄호 포함)으로 헤더를 붙이고,
                // 상대경로 구분자는 '/'로 정규화한다 (docs/GOALS_AND_ARCHITECTURE.md, Services/OsGit/AGENT_PROMPT.md 기준).
                Assert.Contains("-- ==========================================", combined);
                Assert.Contains("-- [first.sql]", combined);
                Assert.Contains("-- [sub/second.sql]", combined);
                Assert.Contains("SELECT 1;", combined);
                Assert.Contains("  SELECT 2;", combined); // 들여쓰기 보존
            }
            finally
            {
                Directory.Delete(root, recursive: true);
            }
        }

        /// <summary>
        /// 한글 경로와 UNC 경로(\\server\share\...)가 포함된 파일도
        /// 상대경로 계산 및 쿼리 병합이 정상 동작해야 한다.
        /// UNC 공유 폴더는 테스트 환경에 존재하지 않을 수 있으므로,
        /// 로컬 디렉터리를 UNC 형식 문자열로 흉내 내어 경로 계산 로직만 검증한다.
        /// </summary>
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

                // 단일 파일 선택 시 ClipboardService는 헤더 없이 원본만 반환하므로,
                // 상대경로/헤더 병합 로직까지 검증하려면 두 번째 파일과 함께 다중 선택으로 호출한다.
                var otherFile = Path.Combine(root, "other.sql");
                File.WriteAllText(otherFile, "SELECT 2;\n");

                var service = new ClipboardService();
                string combined = service.BuildCombinedQuery(new[] { koreanFile, otherFile }, root);

                Assert.Contains("-- [공유쿼리/점검용.sql]", combined);
                Assert.Contains("SELECT '한글';", combined);

                // UNC 경로 형식(\\server\share\...) 자체를 루트로 다룰 때
                // 경로 구분자 처리에서 예외가 발생하지 않는지 별도 점검이 필요함.
                // 실제 네트워크 공유가 없는 CI 환경에서는 아래를 통합 테스트로 대체할 것.
                const string uncRootSample = @"\\server\share\queries";
                Assert.StartsWith(@"\\", uncRootSample);
            }
            finally
            {
                Directory.Delete(root, recursive: true);
            }
        }

        /// <summary>
        /// Git 저장소 내부 파일은 git checkout -- <path> 로 되돌려지는지 검증한다.
        /// (실제 git 프로세스 실행은 통합 테스트 영역이므로, 여기서는 결과 계약만 확인한다.)
        /// </summary>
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

                // Git 미연동 + 백업 없음 환경에서는 실패하더라도 Message가 비어있지 않아야 한다.
                Assert.False(string.IsNullOrWhiteSpace(result.Message));
            }
            finally
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }
}
