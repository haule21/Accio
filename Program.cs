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
            // 창 모드는 한 번에 하나만: 새로 실행하면 이미 떠 있는(트레이에 숨은) 이전 Accio를 닫고 새 버전이 뜬다.
            // 그래야 다시 빌드한 최신 exe가 항상 적용되고, 옛 창이 exe 파일을 잠가 빌드가 실패하는 일도 줄어든다.
            using var instance = SingleInstance.TakeOver();

            System.Windows.Forms.Application.EnableVisualStyles();
            System.Windows.Forms.Application.SetCompatibleTextRenderingDefault(false);
            var form = new Forms.MainPopupForm(treeService, actionService);
            instance.ListenForShutdown(form.RequestExit);
            System.Windows.Forms.Application.Run(form);
        }
    }

    /// <summary>
    /// 창 모드 Accio를 하나만 유지한다. 나중에 실행된 쪽이 이긴다(이전 인스턴스에 종료를 요청).
    /// MCP 모드(--mcp)는 AI 툴이 따로 띄우는 프로세스이므로 여기에 참여하지 않는다.
    /// </summary>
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
                // 이전 Accio에 종료 요청 후 넘겨받을 때까지 잠시 기다린다.
                shutdown.Set();
                if (!instance.TryAcquire(TimeSpan.FromSeconds(8)))
                {
                    Console.Error.WriteLine("[Accio] 이전 실행 중인 Accio가 응답하지 않아 함께 실행합니다.");
                }
            }

            shutdown.Reset(); // 넘겨받았으니 남은 종료 신호는 지운다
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
                _owned = true; // 이전 Accio가 비정상 종료됨
            }
            return _owned;
        }

        /// <summary>다음에 실행된 Accio가 종료를 요청하면 <paramref name="onShutdown"/>을 호출한다.</summary>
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
