using System;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using Accio.Services.Core;
using Accio.Services.OsGit;

namespace Accio.Mcp
{
    // 구현 방식 선택 이유 (Implementation choice rationale):
    // 이 프로젝트에는 NuGet 패키지 복원 인프라(csproj/lock 파일)가 아직 확정되지 않았고,
    // ModelContextProtocol / ModelContextProtocol.Server 공식 C# SDK를 전제로 하면 다른 Worker들의
    // 빌드가 패키지 복원 실패 시 깨질 위험이 있다. 반면 MCP의 stdio 트랜스포트 규격 자체는 단순하다:
    // 줄바꿈으로 구분된(UTF-8, 한 메시지 = 한 줄) JSON-RPC 2.0 메시지를 stdin/stdout으로 주고받는다.
    // 따라서 외부 SDK 의존성 없이 표준 입출력 기반으로 JSON-RPC를 직접 처리하는 경량 구현을 선택했다.
    // 이 방식은 추가 패키지 설치 없이 .NET 8 BCL(System.Text.Json)만으로 안정적으로 동작한다.
    /// <summary>
    /// Minimal stdio JSON-RPC 2.0 server implementing the MCP "tools" surface for Accio.
    /// Never writes to stdout except for protocol responses, and never uses Console.WriteLine
    /// for logging (would corrupt the stdio stream) - all diagnostics go to Console.Error.
    /// </summary>
    public sealed class McpServerRunner
    {
        private const string ProtocolVersion = "2024-11-05";
        private readonly QueryMcpTools _tools;

        public McpServerRunner(IQueryTreeService treeService, IQueryActionService actionService)
        {
            _tools = new QueryMcpTools(treeService, actionService);
        }

        public async Task RunAsync()
        {
            Console.Error.WriteLine("[Accio.Mcp] MCP stdio server starting...");

            using var stdin = Console.OpenStandardInput();
            using var reader = new StreamReader(stdin, Encoding.UTF8);
            using var stdout = Console.OpenStandardOutput();
            await using var writer = new StreamWriter(stdout, new UTF8Encoding(false)) { AutoFlush = true };

            string? line;
            while ((line = await reader.ReadLineAsync()) != null)
            {
                if (string.IsNullOrWhiteSpace(line))
                {
                    continue;
                }

                JsonNode? response;
                try
                {
                    response = HandleLine(line);
                }
                catch (Exception ex)
                {
                    Console.Error.WriteLine($"[Accio.Mcp] Unhandled error: {ex}");
                    response = BuildError(null, -32603, ex.Message);
                }

                if (response != null)
                {
                    await writer.WriteLineAsync(response.ToJsonString());
                }
            }

            Console.Error.WriteLine("[Accio.Mcp] stdin closed, MCP server exiting.");
        }

        private JsonNode? HandleLine(string line)
        {
            JsonNode? request;
            try
            {
                request = JsonNode.Parse(line);
            }
            catch (JsonException ex)
            {
                Console.Error.WriteLine($"[Accio.Mcp] Failed to parse JSON-RPC message: {ex.Message}");
                return BuildError(null, -32700, "Parse error");
            }

            var id = request?["id"]?.DeepClone();
            var method = request?["method"]?.GetValue<string>();

            if (string.IsNullOrEmpty(method))
            {
                return BuildError(id, -32600, "Invalid request: missing method");
            }

            // Notifications (no "id") never get a response, per JSON-RPC 2.0.
            bool isNotification = id == null;

            try
            {
                var result = Dispatch(method, request?["params"]);
                return isNotification ? null : BuildResult(id, result);
            }
            catch (McpToolException ex)
            {
                return isNotification ? null : BuildError(id, ex.Code, ex.Message);
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"[Accio.Mcp] Error handling '{method}': {ex}");
                return isNotification ? null : BuildError(id, -32603, ex.Message);
            }
        }

        private JsonNode? Dispatch(string method, JsonNode? @params)
        {
            switch (method)
            {
                case "initialize":
                    return new JsonObject
                    {
                        ["protocolVersion"] = ProtocolVersion,
                        ["capabilities"] = new JsonObject { ["tools"] = new JsonObject() },
                        ["serverInfo"] = new JsonObject
                        {
                            ["name"] = "accio-mcp-server",
                            ["version"] = "1.0.0"
                        }
                    };

                case "notifications/initialized":
                case "initialized":
                    return null;

                case "tools/list":
                    return BuildToolsList();

                case "tools/call":
                    return CallTool(@params);

                case "ping":
                    return new JsonObject();

                default:
                    throw new McpToolException(-32601, $"Method not found: {method}");
            }
        }

        private static JsonNode BuildToolsList()
        {
            var tools = new JsonArray
            {
                new JsonObject
                {
                    ["name"] = "list_query_tree",
                    ["description"] = "현재 설정된 루트 폴더의 DB별 쿼리 트리를 반환합니다.",
                    ["inputSchema"] = new JsonObject
                    {
                        ["type"] = "object",
                        ["properties"] = new JsonObject(),
                        ["required"] = new JsonArray()
                    }
                },
                new JsonObject
                {
                    ["name"] = "get_queries",
                    ["description"] = "요청한 상대 경로들의 쿼리 내용을 주석 구분 포맷으로 합쳐서 반환합니다.",
                    ["inputSchema"] = new JsonObject
                    {
                        ["type"] = "object",
                        ["properties"] = new JsonObject
                        {
                            ["paths"] = new JsonObject
                            {
                                ["type"] = "array",
                                ["items"] = new JsonObject { ["type"] = "string" }
                            }
                        },
                        ["required"] = new JsonArray { "paths" }
                    }
                },
                new JsonObject
                {
                    ["name"] = "search_queries",
                    ["description"] = "파일명 및 쿼리 본문을 키워드로 검색합니다 (로컬/UNC 공유폴더 포함).",
                    ["inputSchema"] = new JsonObject
                    {
                        ["type"] = "object",
                        ["properties"] = new JsonObject
                        {
                            ["keyword"] = new JsonObject { ["type"] = "string" }
                        },
                        ["required"] = new JsonArray { "keyword" }
                    }
                }
            };

            return new JsonObject { ["tools"] = tools };
        }

        private JsonNode CallTool(JsonNode? @params)
        {
            var name = @params?["name"]?.GetValue<string>();
            var arguments = @params?["arguments"];

            if (string.IsNullOrEmpty(name))
            {
                throw new McpToolException(-32602, "Missing tool name");
            }

            JsonNode content;
            try
            {
                content = name switch
                {
                    "list_query_tree" => _tools.ListQueryTree(),
                    "get_queries" => JsonValue.Create(_tools.GetQueries(ReadStringArray(arguments, "paths"))),
                    "search_queries" => _tools.SearchQueries(ReadRequiredString(arguments, "keyword")),
                    _ => throw new McpToolException(-32601, $"Unknown tool: {name}")
                };
            }
            catch (McpToolException)
            {
                throw;
            }
            catch (Exception ex)
            {
                return new JsonObject
                {
                    ["content"] = new JsonArray
                    {
                        new JsonObject { ["type"] = "text", ["text"] = ex.Message }
                    },
                    ["isError"] = true
                };
            }

            var text = content is JsonValue value && value.TryGetValue<string>(out var s)
                ? s
                : content.ToJsonString();

            return new JsonObject
            {
                ["content"] = new JsonArray
                {
                    new JsonObject { ["type"] = "text", ["text"] = text }
                }
            };
        }

        private static string[] ReadStringArray(JsonNode? arguments, string key)
        {
            var arr = arguments?[key] as JsonArray;
            if (arr == null)
            {
                throw new McpToolException(-32602, $"Missing or invalid argument: {key}");
            }

            var values = new string[arr.Count];
            for (int i = 0; i < arr.Count; i++)
            {
                values[i] = arr[i]?.GetValue<string>() ?? string.Empty;
            }
            return values;
        }

        private static string ReadRequiredString(JsonNode? arguments, string key)
        {
            var value = arguments?[key]?.GetValue<string>();
            if (string.IsNullOrEmpty(value))
            {
                throw new McpToolException(-32602, $"Missing or invalid argument: {key}");
            }
            return value;
        }

        private static JsonNode BuildResult(JsonNode? id, JsonNode? result)
        {
            return new JsonObject
            {
                ["jsonrpc"] = "2.0",
                ["id"] = id,
                ["result"] = result ?? new JsonObject()
            };
        }

        private static JsonNode BuildError(JsonNode? id, int code, string message)
        {
            return new JsonObject
            {
                ["jsonrpc"] = "2.0",
                ["id"] = id,
                ["error"] = new JsonObject
                {
                    ["code"] = code,
                    ["message"] = message
                }
            };
        }

        private sealed class McpToolException : Exception
        {
            public int Code { get; }

            public McpToolException(int code, string message) : base(message)
            {
                Code = code;
            }
        }
    }
}
