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
        private static void Main(string[] args)
        {
            bool isMcpMode = args != null && Array.Exists(args, a => string.Equals(a, "--mcp", StringComparison.OrdinalIgnoreCase));

            IQueryTreeService treeService = new FileTreeService();
            IQueryActionService actionService = new QueryActionService();

            Accio.Services.Core.RemoteSources.AllowInteractive = !isMcpMode;

            if (isMcpMode)
            {
                Console.Error.WriteLine("[Accio] Starting in MCP stdio server mode (--mcp).");
                var runner = new McpServerRunner(treeService, actionService);
                runner.RunAsync().GetAwaiter().GetResult();
                return;
            }

            using var instance = SingleInstance.TakeOver();

            System.Windows.Forms.Application.EnableVisualStyles();
            System.Windows.Forms.Application.SetCompatibleTextRenderingDefault(false);
            System.Windows.Forms.Application.SetUnhandledExceptionMode(System.Windows.Forms.UnhandledExceptionMode.CatchException);
            System.Windows.Forms.Application.ThreadException += (_, e) =>
                System.Windows.Forms.MessageBox.Show("작업 중 문제가 생겼어요.\n\n" + e.Exception.Message, "Accio", System.Windows.Forms.MessageBoxButtons.OK, System.Windows.Forms.MessageBoxIcon.Warning);
            var form = new Forms.MainPopupForm(treeService, actionService);
            instance.ListenForShutdown(form.RequestExit);
            System.Windows.Forms.Application.Run(form);
        }
    }

    internal sealed class SingleInstance : IDisposable
    {
        private const string MutexName = @"Local\Accio.Gui.Instance";
        private const string ShutdownEventName = @"Local\Accio.Gui.Shutdown";

        private readonly System.Threading.Mutex _mutex;
        private readonly System.Threading.EventWaitHandle _shutdown;
        private readonly System.Threading.EventWaitHandle _stopListening = new(false, System.Threading.EventResetMode.ManualReset);
        private bool _owned;

        private SingleInstance(System.Threading.Mutex mutex, System.Threading.EventWaitHandle shutdown)
        {
            _mutex = mutex;
            _shutdown = shutdown;
        }

        public static SingleInstance TakeOver()
        {
            var mutex = new System.Threading.Mutex(false, MutexName);
            var shutdown = new System.Threading.EventWaitHandle(false, System.Threading.EventResetMode.AutoReset, ShutdownEventName);
            var instance = new SingleInstance(mutex, shutdown);

            if (!instance.TryAcquire(TimeSpan.Zero))
            {
                shutdown.Set();
                if (!instance.TryAcquire(TimeSpan.FromSeconds(8)))
                {
                    Console.Error.WriteLine("[Accio] 이전 실행 중인 Accio가 응답하지 않아 함께 실행합니다.");
                }
            }

            shutdown.Reset();
            return instance;
        }

        private bool TryAcquire(TimeSpan timeout)
        {
            try
            {
                _owned = _mutex.WaitOne(timeout);
            }
            catch (System.Threading.AbandonedMutexException)
            {
                _owned = true;
            }
            return _owned;
        }

        public void ListenForShutdown(Action onShutdown)
        {
            var thread = new System.Threading.Thread(() =>
            {
                var index = System.Threading.WaitHandle.WaitAny(new System.Threading.WaitHandle[] { _shutdown, _stopListening });
                if (index == 0)
                {
                    onShutdown();
                }
            })
            {
                IsBackground = true,
                Name = "Accio.SingleInstance",
            };
            thread.Start();
        }

        public void Dispose()
        {
            _stopListening.Set();
            if (_owned)
            {
                try
                {
                    _mutex.ReleaseMutex();
                }
                catch (ApplicationException)
                {
                }
            }
            _mutex.Dispose();
            _shutdown.Dispose();
        }
    }
}
