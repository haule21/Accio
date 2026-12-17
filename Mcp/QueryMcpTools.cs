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

        public JsonNode ListQueryTree()
        {
            var rootPath = ResolveRootPath();
            var tree = _treeService.LoadTree(rootPath);
            return NodeToJson(tree);
        }

        public string GetQueries(IEnumerable<string> relativePaths)
        {
            if (relativePaths == null) throw new ArgumentNullException(nameof(relativePaths));
            var rootPath = ResolveRootPath();

            List<string> fullPaths;
            if (QueryContent.IsRemote(rootPath))
            {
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
