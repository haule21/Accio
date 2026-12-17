using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Accio.Models;
using Accio.Services.Core;
using Xunit;

namespace Accio.Tests
{
    public class CoreTests
    {
        private static string CreateTempRoot()
        {
            var root = Path.Combine(Path.GetTempPath(), "AccioTests_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            return root;
        }

        [Fact]
        public void LoadTree_PreservesCustomOrder_AndAppendsNewFilesAlphabetically()
        {
            var root = CreateTempRoot();
            try
            {
                File.WriteAllText(Path.Combine(root, "b.sql"), "SELECT 1;");
                File.WriteAllText(Path.Combine(root, "a.sql"), "SELECT 2;");
                File.WriteAllText(Path.Combine(root, "z.sql"), "SELECT 3;");
                File.WriteAllText(Path.Combine(root, "y.sql"), "SELECT 4;");

                var state = new AppState
                {
                    LastRootPath = root,
                    CustomOrder = new Dictionary<string, List<string>>
                    {
                        [""] = new List<string> { "b.sql", "a.sql" }
                    },
                    HiddenPaths = new HashSet<string>()
                };

                var stateManager = new StateManager();
                stateManager.SaveState(state);

                var treeService = new FileTreeService(stateManager);
                QueryNode rootNode = treeService.LoadTree(root);

                var names = rootNode.Children.Select(c => c.Name).ToList();

                Assert.Equal(new[] { "b.sql", "a.sql", "y.sql", "z.sql" }, names);
            }
            finally
            {
                Directory.Delete(root, recursive: true);
            }
        }

        [Fact]
        public void LoadTree_FiltersHiddenPaths_WithoutDeletingFiles()
        {
            var root = CreateTempRoot();
            try
            {
                var hiddenFile = Path.Combine(root, "secret.sql");
                File.WriteAllText(hiddenFile, "SELECT 'hidden';");
                File.WriteAllText(Path.Combine(root, "visible.sql"), "SELECT 'visible';");

                var state = new AppState
                {
                    LastRootPath = root,
                    CustomOrder = new Dictionary<string, List<string>>(),
                    HiddenPaths = new HashSet<string> { "secret.sql" }
                };

                var stateManager = new StateManager();
                stateManager.SaveState(state);

                var treeService = new FileTreeService(stateManager);
                QueryNode rootNode = treeService.LoadTree(root);

                var names = rootNode.Children.Select(c => c.Name).ToList();

                Assert.DoesNotContain("secret.sql", names);
                Assert.Contains("visible.sql", names);
                Assert.True(File.Exists(hiddenFile), "HidePath는 논리 삭제일 뿐, 실제 파일을 지우면 안 된다.");
            }
            finally
            {
                Directory.Delete(root, recursive: true);
            }
        }

        [Fact]
        public void LoadTree_HandlesKoreanFileNames()
        {
            var root = CreateTempRoot();
            try
            {
                var koreanDir = Path.Combine(root, "쿼리모음");
                Directory.CreateDirectory(koreanDir);
                File.WriteAllText(Path.Combine(koreanDir, "일일점검.sql"), "SELECT 1;");

                var stateManager = new StateManager();
                var treeService = new FileTreeService(stateManager);
                QueryNode rootNode = treeService.LoadTree(root);

                var dirNode = rootNode.Children.FirstOrDefault(c => c.Name == "쿼리모음");
                Assert.NotNull(dirNode);
                Assert.Contains(dirNode!.Children, c => c.Name == "일일점검.sql");
            }
            finally
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }
}
