using System;
using System.Drawing;
using System.IO;
using System.Threading.Tasks;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Accio.Controls;
using Accio.Models;
using Accio.Services.Core;
using Accio.Services.Core.Auth;
using Accio.Services.OsGit;

namespace Accio.Forms;

/// <summary>
/// 트레이 상주형 소형 팝업 메인 창.
/// 네이티브 타이틀바 없이(FormBorderStyle.None), 커스텀 헤더(핀 고정/해제, 폴더 선택,
/// Git 동기화, 복사 잠금, 닫기)와 QueryTreeView를 호스팅한다.
/// 헤더 드래그로 창 이동, 가장자리 드래그로 크기 조절을 직접 처리한다.
/// 비즈니스 로직은 전부 IQueryTreeService / IQueryActionService에 위임한다.
/// </summary>
public sealed class MainPopupForm : Form
{
    private readonly IQueryTreeService _treeService;
    private readonly IQueryActionService _actionService;

    private readonly NotifyIcon _notifyIcon;
    private readonly ContextMenuStrip _trayMenu;
    private readonly ContextMenuStrip _folderMenu;

    private readonly Panel _headerPanel;
    private readonly Button _pinButton;
    private readonly Button _folderButton;
    private readonly Button _gitSyncButton;
    private readonly Button _copyLockButton;
    private readonly Button _closeButton;
    private readonly ToolTip _toolTip;
    private readonly Label _statusLabel;
    private readonly QueryTreeView _treeView;
    private readonly System.Windows.Forms.Timer _statusClearTimer;
    private readonly System.Windows.Forms.Timer _statusFlashTimer;
    private Font? _statusRegularFont;
    private Font? _statusBoldFont;
    private readonly Color _statusLabelDefaultBackColor = SystemColors.Control;
    private static readonly Color CopyFlashColor = Color.FromArgb(198, 239, 206);

    private const int ResizeBorderThickness = 4;

    private string _rootPath = string.Empty;
    private bool _isExiting;

    [DllImport("user32.dll")]
    private static extern bool ReleaseCapture();

    [DllImport("user32.dll")]
    private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

    private const int WM_NCLBUTTONDOWN = 0x00A1;
    private const int WM_NCHITTEST = 0x0084;
    private const int HTCAPTION = 2;
    private const int HTLEFT = 10;
    private const int HTRIGHT = 11;
    private const int HTTOP = 12;
    private const int HTTOPLEFT = 13;
    private const int HTTOPRIGHT = 14;
    private const int HTBOTTOM = 15;
    private const int HTBOTTOMLEFT = 16;
    private const int HTBOTTOMRIGHT = 17;

    public MainPopupForm(IQueryTreeService treeService, IQueryActionService actionService)
    {
        _treeService = treeService ?? throw new ArgumentNullException(nameof(treeService));
        _actionService = actionService ?? throw new ArgumentNullException(nameof(actionService));

        Text = "Accio";
        // 네이티브 타이틀바(윈도우 기본 헤더) 없이, 커스텀 헤더 패널 + 테두리 드래그만으로
        // 이동/크기조절을 직접 처리한다 (WndProc의 WM_NCHITTEST 오버라이드, 아래 참고).
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        Width = 360;
        Height = 480;
        MinimumSize = new Size(260, 220);
        Padding = new Padding(ResizeBorderThickness);
        BackColor = Color.FromArgb(70, 70, 76); // 패딩 영역이 얇은 테두리(크기조절 손잡이)로 보이게 함

        _toolTip = new ToolTip { AutoPopDelay = 6000, InitialDelay = 300, ReshowDelay = 100 };

        _headerPanel = new Panel { Dock = DockStyle.Top, Height = 36, BackColor = SystemColors.ControlLight };
        _pinButton = new Button { Text = "📌", Width = 32, Dock = DockStyle.Left };
        _folderButton = new Button { Text = "📁", Width = 32, Dock = DockStyle.Left };
        _gitSyncButton = new Button { Text = "🔄", Width = 32, Dock = DockStyle.Left };
        _copyLockButton = new Button { Text = "📋", Width = 32, Dock = DockStyle.Left };
        _closeButton = new Button { Text = "✕", Width = 32, Dock = DockStyle.Right };

        _pinButton.Click += PinButton_Click;
        _folderMenu = new ContextMenuStrip();
        _folderMenu.Items.Add("📂 로컬 폴더 선택...", null, (_, _) => SelectLocalFolder());
        _folderMenu.Items.Add("🌐 경로 / Git / 클라우드 드라이브 주소 입력...", null, (_, _) => ConnectSource());
        _folderMenu.Items.Add(new ToolStripSeparator());
        _folderMenu.Items.Add("🔑 계정 연결 (Google Drive / OneDrive·SharePoint·Teams)...", null, (_, _) => ShowAccounts());
        _folderButton.Click += FolderButton_Click;
        _gitSyncButton.Click += GitSyncButton_Click;
        _copyLockButton.Click += CopyLockButton_Click;
        _closeButton.Click += (_, _) => HideToTray();

        _toolTip.SetToolTip(_pinButton, "창을 항상 다른 창 위에 고정합니다 (다시 누르면 해제)");
        _toolTip.SetToolTip(_folderButton, "쿼리를 불러올 폴더를 선택하거나, 드라이브 경로 / Git / 클라우드 드라이브 주소를 입력합니다");
        _toolTip.SetToolTip(_closeButton, "창을 닫지 않고 트레이로 숨깁니다 (트레이 아이콘을 더블클릭하면 다시 열림)");

        // 비활성화된 버튼은 회색으로 덮어 한눈에 구분되게 한다.
        foreach (var b in new[] { _pinButton, _folderButton, _gitSyncButton, _copyLockButton })
        {
            ApplyDisabledLook(b);
        }

        // Dock.Left 컨트롤은 추가 역순으로 배치되므로 순서에 유의
        _headerPanel.Controls.Add(_closeButton);
        _headerPanel.Controls.Add(_gitSyncButton);
        _headerPanel.Controls.Add(_copyLockButton);
        _headerPanel.Controls.Add(_folderButton);
        _headerPanel.Controls.Add(_pinButton);

        // 헤더 패널의 빈 배경(버튼이 아닌 영역)을 드래그하면 창이 이동한다.
        _headerPanel.MouseDown += HeaderPanel_MouseDown;

        _statusLabel = new Label
        {
            Dock = DockStyle.Bottom,
            Height = 22,
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(6, 0, 0, 0),
            Text = string.Empty,
            BackColor = SystemColors.Control,
        };
        _statusRegularFont = _statusLabel.Font;
        _statusBoldFont = new Font(_statusRegularFont, FontStyle.Bold);

        _treeView = new QueryTreeView { Dock = DockStyle.Fill };
        _treeView.Initialize(_treeService, _actionService);
        _treeView.StatusMessage += OnTreeStatusMessage;
        _treeView.QuickEditRequested += OnQuickEditRequested;
        _treeView.ChangeFolderRequested += SelectLocalFolder;
        _treeView.ConnectRepositoryRequested += ConnectSource;

        Controls.Add(_treeView);
        Controls.Add(_statusLabel);
        Controls.Add(_headerPanel);

        UpdateCopyLockButtonAppearance();

        _statusClearTimer = new System.Windows.Forms.Timer { Interval = 2500 };
        _statusClearTimer.Tick += (_, _) =>
        {
            _statusLabel.Text = string.Empty;
            _statusClearTimer.Stop();
        };

        _statusFlashTimer = new System.Windows.Forms.Timer { Interval = 450 };
        _statusFlashTimer.Tick += (_, _) =>
        {
            _statusLabel.BackColor = _statusLabelDefaultBackColor;
            _statusLabel.Font = _statusRegularFont!;
            _statusFlashTimer.Stop();
        };

        _trayMenu = new ContextMenuStrip();
        _trayMenu.Items.Add("열기", null, (_, _) => RestoreFromTray());
        _trayMenu.Items.Add(new ToolStripSeparator());
        _trayMenu.Items.Add("종료", null, (_, _) => ExitApplication());

        _notifyIcon = new NotifyIcon
        {
            Icon = SystemIcons.Application,
            Text = "Accio",
            Visible = true,
            ContextMenuStrip = _trayMenu,
        };
        _notifyIcon.DoubleClick += (_, _) => RestoreFromTray();

        _treeService.TreeChanged += OnTreeChanged;
        CloudAuth.InteractiveLoginStarting += OnInteractiveLoginStarting;

        Load += MainPopupForm_Load;
        FormClosing += MainPopupForm_FormClosing;
    }

    private void MainPopupForm_Load(object? sender, EventArgs e)
    {
        var state = _treeService.LoadState();
        _rootPath = state.LastRootPath ?? string.Empty;
        TopMost = state.IsPinned;
        UpdatePinButtonAppearance();

        if (state.WindowBounds is { } wb && wb.Width > 0 && wb.Height > 0)
        {
            Bounds = new Rectangle(wb.X, wb.Y, wb.Width, wb.Height);
        }

        UpdateSyncButtonState();
        if (!string.IsNullOrEmpty(_rootPath))
        {
            _ = ReloadTreeAsync(showErrorDialog: false);
        }
    }

    private void MainPopupForm_FormClosing(object? sender, FormClosingEventArgs e)
    {
        if (_isExiting)
        {
            SaveCurrentState();
            _notifyIcon.Visible = false;
            return;
        }

        e.Cancel = true;
        HideToTray();
    }

    private void HideToTray()
    {
        SaveCurrentState();
        Hide();
    }

    private void RestoreFromTray()
    {
        Show();
        WindowState = FormWindowState.Normal;
        Activate();
        BringToFront();
    }

    private void ExitApplication()
    {
        _isExiting = true;
        Close();
        Application.Exit();
    }

    private void SaveCurrentState()
    {
        var state = _treeService.LoadState();
        state.LastRootPath = _rootPath;
        state.IsPinned = TopMost;
        state.WindowBounds = new Accio.Models.WindowBounds
        {
            X = Bounds.X,
            Y = Bounds.Y,
            Width = Bounds.Width,
            Height = Bounds.Height,
        };
        _treeService.SaveState(state);
    }

    /// <summary>
    /// 네이티브 타이틀바가 없는(FormBorderStyle.None) 창에서 가장자리(Padding 영역)를 잡아
    /// 크기를 조절할 수 있게 한다. 헤더를 통한 이동은 <see cref="HeaderPanel_MouseDown"/>에서 처리한다.
    /// </summary>
    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WM_NCHITTEST)
        {
            var screenPoint = new Point(unchecked((short)(long)m.LParam), unchecked((short)((long)m.LParam >> 16)));
            var p = PointToClient(screenPoint);

            bool left = p.X <= ResizeBorderThickness;
            bool right = p.X >= ClientSize.Width - ResizeBorderThickness;
            bool top = p.Y <= ResizeBorderThickness;
            bool bottom = p.Y >= ClientSize.Height - ResizeBorderThickness;

            int? hit = (top, left, right, bottom) switch
            {
                (true, true, _, _) => HTTOPLEFT,
                (true, _, true, _) => HTTOPRIGHT,
                (_, true, _, true) => HTBOTTOMLEFT,
                (_, _, true, true) => HTBOTTOMRIGHT,
                (_, true, _, _) => HTLEFT,
                (_, _, true, _) => HTRIGHT,
                (true, _, _, _) => HTTOP,
                (_, _, _, true) => HTBOTTOM,
                _ => null,
            };

            if (hit is { } code)
            {
                m.Result = (IntPtr)code;
                return;
            }
        }

        base.WndProc(ref m);
    }

    /// <summary>
    /// 헤더 패널의 빈 배경(버튼 위가 아닌 곳)을 눌러 드래그하면 창이 이동하도록 한다.
    /// 버튼은 별도의 자식 핸들이라 이 핸들러와 간섭 없이 각자 클릭을 받는다.
    /// </summary>
    private void HeaderPanel_MouseDown(object? sender, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left)
        {
            return;
        }

        ReleaseCapture();
        SendMessage(Handle, WM_NCLBUTTONDOWN, (IntPtr)HTCAPTION, IntPtr.Zero);
    }

    private void CopyLockButton_Click(object? sender, EventArgs e)
    {
        _treeView.CopyDisabled = !_treeView.CopyDisabled;
        UpdateCopyLockButtonAppearance();
        ShowStatus(_treeView.CopyDisabled ? "🔒 복사 비활성화됨 (클릭해도 복사 안 됨)" : "📋 복사 다시 활성화됨");
    }

    private void UpdateCopyLockButtonAppearance()
    {
        _copyLockButton.Text = _treeView.CopyDisabled ? "🔒" : "📋";
        _copyLockButton.BackColor = _treeView.CopyDisabled ? Color.FromArgb(255, 190, 190) : SystemColors.Control;
        _toolTip.SetToolTip(
            _copyLockButton,
            _treeView.CopyDisabled
                ? "복사 잠금 해제 (다시 누르면 클릭 시 복사가 동작합니다)"
                : "클릭해도 클립보드에 복사되지 않도록 잠급니다 (훑어보기 전용)");
    }

    private void PinButton_Click(object? sender, EventArgs e)
    {
        TopMost = !TopMost;
        UpdatePinButtonAppearance();
        SaveCurrentState();
    }

    private void UpdatePinButtonAppearance()
    {
        _pinButton.BackColor = TopMost ? Color.FromArgb(255, 230, 150) : SystemColors.Control;
    }

    private void FolderButton_Click(object? sender, EventArgs e)
    {
        _folderMenu.Show(_folderButton, new Point(0, _folderButton.Height));
    }

    private void SelectLocalFolder()
    {
        using var dialog = new FolderBrowserDialog
        {
            Description = "쿼리 루트 폴더 선택",
            SelectedPath = _rootPath,
        };

        if (dialog.ShowDialog(this) == DialogResult.OK)
        {
            _rootPath = dialog.SelectedPath;
            SaveCurrentState();
            UpdateSyncButtonState();
            _ = ReloadTreeAsync(showErrorDialog: true);
        }
    }

    /// <summary>
    /// 드라이브/UNC 경로 또는 Git 저장소 주소를 직접 입력받아 연결한다.
    /// Git 주소는 clone 없이 API로 폴더 구조를 바로 읽어온다.
    /// </summary>
    private async void ConnectSource()
    {
        using var form = new SourceInputForm(_rootPath);
        if (form.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        var previous = _rootPath;
        var source = form.Source;
        _rootPath = QueryContent.IsRemote(source) ? source.TrimEnd('/') : Path.GetFullPath(source);
        UpdateSyncButtonState();

        if (await ReloadTreeAsync(showErrorDialog: true))
        {
            SaveCurrentState();
        }
        else
        {
            _rootPath = previous;
            UpdateSyncButtonState();
        }
    }

    /// <summary>
    /// 🔄 버튼은 Git 주소로 연결했을 때만 켠다 (원격에서 다시 읽기).
    /// 로컬/드라이브 폴더를 선택한 경우에는 git pull을 쓰지 않으므로 비활성화한다.
    /// </summary>
    private void UpdateSyncButtonState()
    {
        var remote = QueryContent.IsRemote(_rootPath);
        _gitSyncButton.Enabled = remote;
        _toolTip.SetToolTip(_gitSyncButton, remote ? "원격(Git 저장소 / 클라우드 드라이브)에서 폴더 구조와 내용을 다시 읽어옵니다" : string.Empty);
    }

    private async void GitSyncButton_Click(object? sender, EventArgs e)
    {
        if (!QueryContent.IsRemote(_rootPath))
        {
            return;
        }

        _gitSyncButton.Enabled = false;
        try
        {
            RemoteSources.ClearCache();
            if (await ReloadTreeAsync(showErrorDialog: false))
            {
                ShowStatus("🔄 원격에서 다시 읽어왔습니다");
            }
        }
        finally
        {
            UpdateSyncButtonState();
        }
    }

    /// <summary>
    /// 트리를 백그라운드에서 읽어 다시 그린다 (원격 저장소 읽기 중에도 UI가 멈추지 않도록).
    /// </summary>
    private async Task<bool> ReloadTreeAsync(bool showErrorDialog)
    {
        var rootPath = _rootPath;
        if (string.IsNullOrEmpty(rootPath))
        {
            return false;
        }

        var remote = QueryContent.IsRemote(rootPath);
        var previousCursor = Cursor;
        if (remote)
        {
            Cursor = Cursors.WaitCursor;
            _statusLabel.Text = "⏳ 원격에서 폴더 구조를 읽는 중...";
        }

        try
        {
            var root = await Task.Run(() => _treeService.LoadTree(rootPath));
            if (!string.Equals(rootPath, _rootPath, StringComparison.Ordinal))
            {
                return false; // 그 사이 다른 경로로 바뀜
            }

            _treeView.ReloadTree(root, rootPath);
            if (remote)
            {
                ShowStatus($"✅ {root.Name} 불러옴 (원격, 읽기 전용)");
            }
            return true;
        }
        catch (AuthNotConfiguredException ex) when (showErrorDialog)
        {
            _statusLabel.Text = string.Empty;
            var answer = MessageBox.Show(this, ex.Message + "\n\n지금 계정 연결 화면을 열까요?", "계정 연결 필요",
                MessageBoxButtons.YesNo, MessageBoxIcon.Information);
            if (answer == DialogResult.Yes && ShowAccounts() && string.Equals(rootPath, _rootPath, StringComparison.Ordinal))
            {
                return await ReloadTreeAsync(showErrorDialog: true);
            }
            return false;
        }
        catch (Exception ex)
        {
            if (showErrorDialog)
            {
                _statusLabel.Text = string.Empty;
                MessageBox.Show(this, ex.Message, "불러오기 실패", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            else
            {
                ShowStatus("⚠ " + ex.Message);
            }
            return false;
        }
        finally
        {
            if (remote)
            {
                Cursor = previousCursor;
            }
        }
    }

    /// <summary>🔑 계정 연결 화면. 저장 후 닫으면 true.</summary>
    private bool ShowAccounts()
    {
        using var form = new AccountsForm();
        return form.ShowDialog(this) == DialogResult.OK;
    }

    private void OnInteractiveLoginStarting(string providerName)
    {
        if (InvokeRequired)
        {
            BeginInvoke(new Action(() => OnInteractiveLoginStarting(providerName)));
            return;
        }

        _statusClearTimer.Stop();
        _statusLabel.Text = $"🔑 브라우저에서 {providerName} 로그인을 완료해 주세요...";
    }

    /// <summary>
    /// 비활성화 상태일 때 버튼 위를 반투명 회색으로 덮고 회색 테두리를 그려, 눌리지 않는 버튼임이 확실히 보이게 한다.
    /// </summary>
    private static void ApplyDisabledLook(Button button)
    {
        button.EnabledChanged += (_, _) => button.Invalidate();
        button.Paint += (_, e) =>
        {
            if (button.Enabled)
            {
                return;
            }

            using var overlay = new SolidBrush(Color.FromArgb(215, 160, 160, 160));
            e.Graphics.FillRectangle(overlay, button.ClientRectangle);
            using var border = new Pen(Color.FromArgb(120, 120, 120));
            e.Graphics.DrawRectangle(border, 0, 0, button.Width - 1, button.Height - 1);
        };
    }

    private void OnTreeChanged()
    {
        if (InvokeRequired)
        {
            BeginInvoke(new Action(OnTreeChanged));
            return;
        }

        _ = ReloadTreeAsync(showErrorDialog: false);
    }

    private void OnTreeStatusMessage(string message)
    {
        if (InvokeRequired)
        {
            BeginInvoke(new Action(() => OnTreeStatusMessage(message)));
            return;
        }

        ShowStatus(message);
    }

    private void ShowStatus(string message)
    {
        _statusLabel.Text = message;

        // 복사 관련 피드백은 잠깐 배경을 초록색으로 강조하고 굵게 표시해 더 눈에 띄게 한다.
        if (message.Contains("복사"))
        {
            _statusLabel.BackColor = CopyFlashColor;
            _statusLabel.Font = _statusBoldFont!;
            _statusFlashTimer.Stop();
            _statusFlashTimer.Start();
        }

        _statusClearTimer.Stop();
        _statusClearTimer.Start();
    }

    private void OnQuickEditRequested(QueryNode node)
    {
        using var form = new QuickEditForm(node);
        form.ShowDialog(this);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _treeService.TreeChanged -= OnTreeChanged;
            CloudAuth.InteractiveLoginStarting -= OnInteractiveLoginStarting;
            _folderMenu.Dispose();
            _notifyIcon.Dispose();
            _statusClearTimer.Dispose();
            _statusFlashTimer.Dispose();
            _statusBoldFont?.Dispose();
            _toolTip.Dispose();
        }
        base.Dispose(disposing);
    }
}
