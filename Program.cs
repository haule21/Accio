using System;
using System.Threading.Tasks;
using Accio.Mcp;
using Accio.Services.Core;
using Accio.Services.OsGit;

namespace Accio
{
    internal static class Program
    {
        // NOTE: Main is intentionally synchronous (not `async Task Main`).
        // Mixing an async entry point with [STAThread] is unreliable on .NET --
        // the apartment state set for the synthesized wrapper can be lost before
        // WinForms creates its first window handle, which is what produced:
        //   "DragDrop을 등록하지 못했습니다. ... 현재 스레드를 STA ... 설정해야 합니다."
        // Keeping Main synchronous and only awaiting internally (via GetAwaiter().GetResult())
        // guarantees the thread that runs Main stays STA for the whole process lifetime.
        [STAThread]
        private static void Main(string[] args)
        {
            bool isMcpMode = args != null && Array.Exists(args, a => string.Equals(a, "--mcp", StringComparison.OrdinalIgnoreCase));

            // IQueryTreeService / IQueryActionService are implemented by Worker 1 (FileTreeService)
            // and Worker 3 (QueryActionService) respectively. Both GUI and MCP modes share the same
            // instances so custom order / hidden-path state stays consistent.
            IQueryTreeService treeService = new FileTreeService();
            IQueryActionService actionService = new QueryActionService();

            // 비공개 Git 저장소 로그인 창(Git 자격 증명 관리자)은 GUI 모드에서만 띄운다.
            // MCP 모드는 이 PC의 Git에 이미 저장된 로그인 정보만 사용한다.
            Accio.Services.Core.RemoteSources.AllowInteractive = !isMcpMode;

            if (isMcpMode)
            {
                Console.Error.WriteLine("[Accio] Starting in MCP stdio server mode (--mcp).");
                var runner = new McpServerRunner(treeService, actionService);
                runner.RunAsync().GetAwaiter().GetResult();
                return;
            }

            // TODO(Worker 2): Forms.MainPopupForm is being implemented by another worker.
            // This branch intentionally only references it; it may not compile until that
            // worker's file lands, per this agent's instructions.
            System.Windows.Forms.Application.EnableVisualStyles();
            System.Windows.Forms.Application.SetCompatibleTextRenderingDefault(false);
            System.Windows.Forms.Application.Run(new Forms.MainPopupForm(treeService, actionService));
        }
    }
}
