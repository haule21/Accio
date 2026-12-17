using System;
using System.Threading.Tasks;
using Accio.Mcp;
using Accio.Services.Core;
using Accio.Services.OsGit;

namespace Accio
{
    internal static class Program
    {
        [STAThread]
        private static async Task Main(string[] args)
        {
            bool isMcpMode = args != null && Array.Exists(args, a => string.Equals(a, "--mcp", StringComparison.OrdinalIgnoreCase));

            // IQueryTreeService / IQueryActionService are implemented by Worker 1 (FileTreeService)
            // and Worker 3 (QueryActionService) respectively. Both GUI and MCP modes share the same
            // instances so custom order / hidden-path state stays consistent.
            IQueryTreeService treeService = new FileTreeService();
            IQueryActionService actionService = new QueryActionService();

            if (isMcpMode)
            {
                Console.Error.WriteLine("[Accio] Starting in MCP stdio server mode (--mcp).");
                var runner = new McpServerRunner(treeService, actionService);
                await runner.RunAsync();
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
