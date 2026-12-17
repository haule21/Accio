using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using Accio.Models;
using Accio.Services.Core;
using Accio.Services.OsGit;

namespace Accio.Mcp
{
    /// <summary>
    /// Implements the three Accio MCP tools (list_query_tree, get_queries, search_queries)
    /// on top of the shared Worker 1 / Worker 3 services, so the MCP server sees exactly the
    /// same tree, custom order and hidden-path state as the WinForms GUI.
    /// IMPORTANT: never use Console.WriteLine here (stdio transport). Use Console.Error only.
    /// </summary>
    public sealed class QueryMcpTools
    {
        private readonly IQueryTreeService _treeService;
        private readonly IQueryActionService _actionService;

        public QueryMcpTools(IQueryTreeService treeService, IQueryActionService actionService)
        {
            _treeService = treeService ?? throw new ArgumentNullException(nameof(treeService));
            _actionService = actionService ?? throw new ArgumentNullException(nameof(actionService));
        }

        private string ResolveRootPath()
        {
            var state = _treeService.LoadState();
            if (string.IsNullOrWhiteSpace(state?.LastRootPath))
            {
                throw new InvalidOperationException("No root path is configured yet (AppState.LastRootPath is empty).");
            }
            return state.LastRootPath;
        }

        /// <summary>list_query_tree: returns the full query tree for the currently configured root.</summary>
        public JsonNode ListQueryTree()
        {
            var rootPath = ResolveRootPath();
            var tree = _treeService.LoadTree(rootPath);
            return NodeToJson(tree);
        }

        /// <summary>get_queries(paths[]): returns the combined, comment-delimited content for the given relative paths.</summary>
        public string GetQueries(IEnumerable<string> relativePaths)
        {
            if (relativePaths == null) throw new ArgumentNullException(nameof(relativePaths));
            var rootPath = ResolveRootPath();

            List<string> fullPaths;
            if (QueryContent.IsRemote(rootPath))
            {
                // 원격 저장소: 트리에서 상대 경로에 해당하는 파일 주소를 찾는다.
                var byRelPath = new Dictionary<string, string>(StringComparer.Ordinal);
                CollectFiles(_treeService.LoadTree(rootPath), byRelPath);
                fullPaths = relativePaths
                    .Where(p => !string.IsNullOrWhiteSpace(p))
                    .Select(p => p.Replace('\\', '/').Trim('/'))
                    .Select(p => byRelPath.TryGetValue(p, out var url)
                        ? url
                        : throw new ArgumentException($"Path not found in remote repository: {p}", nameof(relativePaths)))
                    .ToList();
            }
            else
            {
                fullPaths = relativePaths
                    .Where(p => !string.IsNullOrWhiteSpace(p))
                    .Select(p => Path.GetFullPath(Path.Combine(rootPath, p)))
                    .ToList();
            }

            if (fullPaths.Count == 0)
            {
                throw new ArgumentException("At least one path must be provided.", nameof(relativePaths));
            }

            return _actionService.BuildCombinedQuery(fullPaths, rootPath);
        }

        /// <summary>
        /// search_queries(keyword): searches file/folder names and file contents under the current
        /// root (local disk or UNC share) and returns matching relative paths.
        /// </summary>
        public JsonArray SearchQueries(string keyword)
        {
            if (string.IsNullOrWhiteSpace(keyword))
            {
                throw new ArgumentException("keyword must not be empty.", nameof(keyword));
            }

            var rootPath = ResolveRootPath();
            var tree = _treeService.LoadTree(rootPath);

            var results = new JsonArray();
            SearchNode(tree, keyword, results);
            return results;
        }

        private void SearchNode(QueryNode node, string keyword, JsonArray results)
        {
            if (node == null) return;

            if (node.IsDirectory)
            {
                if (node.Children != null)
                {
                    foreach (var child in node.Children)
                    {
                        SearchNode(child, keyword, results);
                    }
                }
                return;
            }

            bool nameMatch = node.Name != null &&
                node.Name.Contains(keyword, StringComparison.OrdinalIgnoreCase);

            bool contentMatch = false;
            try
            {
                if (!nameMatch && (QueryContent.IsRemote(node.FullPath) || File.Exists(node.FullPath)))
                {
                    var text = System.Text.Encoding.UTF8.GetString(QueryContent.ReadAllBytes(node.FullPath));
                    contentMatch = text.Contains(keyword, StringComparison.OrdinalIgnoreCase);
                }
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"[Accio.Mcp] Failed to read '{node.FullPath}' during search: {ex.Message}");
            }

            if (nameMatch || contentMatch)
            {
                var entry = new JsonObject
                {
                    ["name"] = node.Name,
                    ["relativePath"] = node.RelativePath,
                    ["matchType"] = nameMatch ? "name" : "content"
                };
                results.Add(entry);
            }
        }

        private static void CollectFiles(QueryNode node, Dictionary<string, string> byRelPath)
        {
            if (!node.IsDirectory)
            {
                byRelPath[node.RelativePath] = node.FullPath;
                return;
            }
            foreach (var child in node.Children)
            {
                CollectFiles(child, byRelPath);
            }
        }

        private static JsonNode NodeToJson(QueryNode node)
        {
            if (node == null) return null;

            var obj = new JsonObject
            {
                ["name"] = node.Name,
                ["relativePath"] = node.RelativePath,
                ["fullPath"] = node.FullPath,
                ["isDirectory"] = node.IsDirectory
            };

            if (node.Children != null && node.Children.Count > 0)
            {
                var children = new JsonArray();
                foreach (var child in node.Children)
                {
                    children.Add(NodeToJson(child));
                }
                obj["children"] = children;
            }

            return obj;
        }
    }
}
