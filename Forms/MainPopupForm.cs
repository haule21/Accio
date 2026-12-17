using System;
using System.Drawing;
using System.IO;
using System.Threading.Tasks;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Accio.Controls;
using Accio.Models;
using Accio.Services.Core;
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

    /// <summary>"주소로 연결"로 입력한 원래 주소 (Git/클라우드 주소, 드라이브 경로). 📂로 고른 폴더면 null.</summary>
    private string? _sourceAddress;
    private bool _isExiting;
    private bool _disabledTipShown;

    // 헤더 버튼 색상: 켜진 버튼은 기능별 색, 꺼진 버튼은 회색
    private static readonly Color PinOnBack = Color.FromArgb(255, 217, 102), PinOnBorder = Color.FromArgb(212, 160, 23);
    private static readonly Color NeutralBack = Color.White, NeutralBorder = Color.FromArgb(200, 200, 200);
    private static readonly Color FolderBack = Color.FromArgb(220, 234, 254), FolderBorder = Color.FromArgb(91, 141, 239);
    private static readonly Color CopyOnBack = Color.FromArgb(216, 243, 220), CopyOnBorder = Color.FromArgb(64, 160, 96);
    private static readonly Color CopyOffBack = Color.FromArgb(255, 214, 214), CopyOffBorder = Color.FromArgb(217, 83, 79);
    private static readonly Color SyncBack = Color.FromArgb(205, 239, 239), SyncBorder = Color.FromArgb(42, 157, 157);
    private static readonly Color DisabledBack = Color.FromArgb(214, 214, 214), DisabledBorder = Color.FromArgb(168, 168, 168);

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
        _pinButton = CreateHeaderButton("📌", DockStyle.Left);
        _folderButton = CreateHeaderButton("📁", DockStyle.Left);
        _gitSyncButton = CreateHeaderButton("🔄", DockStyle.Left);
        _copyLockButton = CreateHeaderButton("📋", DockStyle.Left);
        _closeButton = CreateHeaderButton("✕", DockStyle.Right);

        _pinButton.Click += PinButton_Click;
        _folderMenu = new ContextMenuStrip();
        _folderMenu.Items.Add("📂 폴더 선택", null, (_, _) => SelectLocalFolder());
        _folderMenu.Items.Add("🔗 주소로 연결", null, (_, _) => ConnectSource());
        _folderButton.Click += FolderButton_Click;
        _gitSyncButton.Click += GitSyncButton_Click;
        _copyLockButton.Click += CopyLockButton_Click;
        _closeButton.Click += (_, _) => HideToTray();

        _toolTip.SetToolTip(_folderButton, "폴더 열기 · 주소로 연결");
        _toolTip.SetToolTip(_closeButton, "트레이로 숨기기");

        // Dock.Left 컨트롤은 추가 역순으로 배치되므로 순서에 유의
        _headerPanel.Controls.Add(_closeButton);
        _headerPanel.Controls.Add(_gitSyncButton);
        _headerPanel.Controls.Add(_copyLockButton);
        _headerPanel.Controls.Add(_folderButton);
        _headerPanel.Controls.Add(_pinButton);

        // 헤더 패널의 빈 배경(버튼이 아닌 영역)을 드래그하면 창이 이동한다.
        _headerPanel.MouseDown += HeaderPanel_MouseDown;

        // 꺼진 버튼에는 툴팁이 뜨지 않으므로, 헤더에서 마우스 위치를 보고 직접 안내한다.
        _headerPanel.MouseMove += HeaderPanel_MouseMove;
        _headerPanel.MouseLeave += (_, _) => HideDisabledTip();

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

        UpdateHeaderButtons();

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

        Load += MainPopupForm_Load;
        FormClosing += MainPopupForm_FormClosing;
    }

    private void MainPopupForm_Load(object? sender, EventArgs e)
    {
        var state = _treeService.LoadState();
        _rootPath = state.LastRootPath ?? string.Empty;
        _sourceAddress = string.IsNullOrWhiteSpace(state.LastSourceAddress) ? null : state.LastSourceAddress;
        _treeView.SourceAddress = _sourceAddress;
        TopMost = state.IsPinned;

        if (state.WindowBounds is { } wb && wb.Width > 0 && wb.Height > 0)
        {
            Bounds = new Rectangle(wb.X, wb.Y, wb.Width, wb.Height);
        }

        UpdateHeaderButtons();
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

    /// <summary>새로 실행된 Accio가 이 창을 닫아 달라고 요청할 때 (다른 스레드에서 호출됨).</summary>
    public void RequestExit()
    {
        if (IsDisposed)
        {
            return;
        }

        if (InvokeRequired)
        {
            BeginInvoke(new Action(ExitApplication));
        }
        else
        {
            ExitApplication();
        }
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
        state.LastSourceAddress = _sourceAddress;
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

    private void HeaderPanel_MouseMove(object? sender, MouseEventArgs e)
    {
        var overDisabledSync = !_gitSyncButton.Enabled && _gitSyncButton.Bounds.Contains(e.Location);
        if (overDisabledSync && !_disabledTipShown)
        {
            _toolTip.Show("새로고침 · Git 주소로 연결했을 때만 사용", _headerPanel, e.X + 12, e.Y + 18, 4000);
            _disabledTipShown = true;
        }
        else if (!overDisabledSync)
        {
            HideDisabledTip();
        }
    }

    private void HideDisabledTip()
    {
        if (_disabledTipShown)
        {
            _toolTip.Hide(_headerPanel);
            _disabledTipShown = false;
        }
    }

    private void CopyLockButton_Click(object? sender, EventArgs e)
    {
        _treeView.CopyDisabled = !_treeView.CopyDisabled;
        UpdateHeaderButtons();
        ShowStatus(_treeView.CopyDisabled ? "🔒 클릭해도 복사 안 함" : "📋 클릭하면 복사");
    }

    private void PinButton_Click(object? sender, EventArgs e)
    {
        TopMost = !TopMost;
        UpdateHeaderButtons();
        SaveCurrentState();
    }

    private void FolderButton_Click(object? sender, EventArgs e)
    {
        _folderMenu.Show(_folderButton, new Point(0, _folderButton.Height));
    }

    private void SelectLocalFolder()
    {
        using var dialog = new FolderBrowserDialog
        {
            Description = "쿼리 폴더 선택",
            SelectedPath = PathProbe.DirectoryExists(_rootPath) == true ? _rootPath : string.Empty,
        };

        if (dialog.ShowDialog(this) == DialogResult.OK)
        {
            SetSource(dialog.SelectedPath, address: null);
            SaveCurrentState();
            _ = ReloadTreeAsync(showErrorDialog: true);
        }
    }

    private void SetSource(string rootPath, string? address)
    {
        _rootPath = rootPath;
        _sourceAddress = address;
        _treeView.SourceAddress = address;
        UpdateHeaderButtons();
    }

    /// <summary>
    /// 🔗 주소로 연결: 드라이브/네트워크 경로, Git 저장소 주소, 클라우드 드라이브 주소.
    /// - Git 주소: 내려받지 않고 API로 바로 읽는다 (비공개면 이 PC의 Git 로그인 사용).
    /// - Teams/SharePoint/OneDrive/Google Drive 주소: 이 PC에 동기화된 폴더를 찾아 연다 (로그인은 동기화 앱이 이미 처리).
    /// </summary>
    private async void ConnectSource()
    {
        using var form = new SourceInputForm(_sourceAddress ?? _rootPath);
        if (form.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        var address = form.Source;
        var rootPath = ResolveAddress(address);
        if (rootPath is null)
        {
            return;
        }

        var (previousRoot, previousAddress) = (_rootPath, _sourceAddress);
        SetSource(rootPath, address);

        if (await ReloadTreeAsync(showErrorDialog: true))
        {
            SaveCurrentState();
            if (CloudLinks.GetKind(address) != CloudLinkKind.None)
            {
                ShowStatus("✅ PC에 동기화된 폴더로 열었어요");
            }
        }
        else
        {
            SetSource(previousRoot, previousAddress);
        }
    }

    /// <summary>입력한 주소를 실제로 열 루트(로컬 경로 또는 Git 주소)로 바꾼다. 열 수 없으면 안내 후 null.</summary>
    private string? ResolveAddress(string address)
    {
        switch (CloudLinks.GetKind(address))
        {
            case CloudLinkKind.Microsoft:
            {
                if (CloudLinks.IsOpaqueShareLink(address))
                {
                    AskOpenInBrowser(address,
                        "공유 링크는 폴더 위치가 숨겨져 있어 바로 열 수 없어요.\n\n" +
                        "1. 브라우저에서 링크를 열고 [동기화] 또는 [내 파일에 바로 가기 추가]를 누르세요.\n" +
                        "2. 그다음 브라우저 주소창의 주소를 붙여넣거나, '이 PC의 클라우드 폴더'에서 고르세요.");
                    return null;
                }

                var local = CloudLinks.ResolveMicrosoftUrl(address, CloudLinks.DetectSyncedFolders());
                if (local is not null && PathProbe.DirectoryExists(local) == true)
                {
                    return local;
                }

                AskOpenInBrowser(address,
                    "이 폴더가 아직 PC에 동기화되어 있지 않아요.\n\n" +
                    "브라우저에서 폴더를 열고 [동기화] 또는 [내 파일에 바로 가기 추가]를 누른 뒤 다시 연결해 주세요.\n" +
                    "(로그인은 PC의 OneDrive 앱이 처리하므로 Accio에는 따로 필요 없어요)");
                return null;
            }

            case CloudLinkKind.GoogleDrive:
            {
                var googleRoot = CloudLinks.FindGoogleDriveRoot();
                if (googleRoot is null)
                {
                    AskOpenInBrowser("https://www.google.com/drive/download/",
                        "Google Drive 폴더는 'PC용 Google Drive'를 설치하면 로그인 없이 열 수 있어요.\n설치 페이지를 열까요?",
                        askOnly: true);
                    return null;
                }

                using var dialog = new FolderBrowserDialog
                {
                    Description = "PC의 Google Drive에서 같은 폴더를 고르세요",
                    UseDescriptionForTitle = true,
                    SelectedPath = googleRoot,
                };
                return dialog.ShowDialog(this) == DialogResult.OK ? dialog.SelectedPath : null;
            }

            default:
                return QueryContent.IsRemote(address) ? address.TrimEnd('/') : Path.GetFullPath(address);
        }
    }

    private void AskOpenInBrowser(string url, string message, bool askOnly = false)
    {
        var text = askOnly ? message : message + "\n\n지금 브라우저에서 열까요?";
        if (MessageBox.Show(this, text, "주소로 연결", MessageBoxButtons.YesNo, MessageBoxIcon.Information) == DialogResult.Yes)
        {
            try
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true });
            }
            catch
            {
                ShowStatus("브라우저를 열지 못했어요");
            }
        }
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
                ShowStatus("🔄 새로 불러왔어요");
            }
        }
        finally
        {
            UpdateHeaderButtons();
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
            _statusLabel.Text = "⏳ 불러오는 중...";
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
                ShowStatus($"✅ {root.Name} 불러옴 (읽기 전용)");
            }
            return true;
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

    // ----- 헤더 버튼 모양 -----

    private static Button CreateHeaderButton(string text, DockStyle dock)
    {
        var button = new Button
        {
            Text = text,
            Width = 34,
            Dock = dock,
            FlatStyle = FlatStyle.Flat,
            Cursor = Cursors.Hand,
            Margin = Padding.Empty,
        };
        button.FlatAppearance.BorderSize = 1;

        // 꺼진 버튼: 회색 바탕 위에 반투명 회색을 한 번 더 덮어 아이콘까지 흐리게 보이게 한다.
        button.EnabledChanged += (_, _) => button.Invalidate();
        button.Paint += (_, e) =>
        {
            if (button.Enabled)
            {
                return;
            }

            using var overlay = new SolidBrush(Color.FromArgb(150, DisabledBack));
            e.Graphics.FillRectangle(overlay, button.ClientRectangle);
            using var border = new Pen(DisabledBorder);
            e.Graphics.DrawRectangle(border, 0, 0, button.Width - 1, button.Height - 1);
        };
        return button;
    }

    private static void SetButtonColors(Button button, Color back, Color border, Color? hover = null)
    {
        button.BackColor = back;
        button.FlatAppearance.BorderColor = border;
        button.FlatAppearance.MouseOverBackColor = hover ?? Blend(back, Color.Black, 0.08f);
        button.FlatAppearance.MouseDownBackColor = Blend(back, Color.Black, 0.16f);
        button.Cursor = button.Enabled ? Cursors.Hand : Cursors.Default;
    }

    private static Color Blend(Color a, Color b, float t)
        => Color.FromArgb(
            (int)(a.R + (b.R - a.R) * t),
            (int)(a.G + (b.G - a.G) * t),
            (int)(a.B + (b.B - a.B) * t));

    /// <summary>
    /// 상태에 맞게 헤더 버튼 색과 툴팁을 갱신한다.
    /// 켜진 버튼 = 기능별 색(노랑 고정 / 파랑 폴더 / 초록·빨강 복사 / 청록 새로고침), 꺼진 버튼 = 회색.
    /// </summary>
    private void UpdateHeaderButtons()
    {
        // 📌 고정
        if (TopMost)
        {
            SetButtonColors(_pinButton, PinOnBack, PinOnBorder);
        }
        else
        {
            SetButtonColors(_pinButton, NeutralBack, NeutralBorder);
        }
        _toolTip.SetToolTip(_pinButton, TopMost ? "고정됨 · 눌러서 해제" : "항상 위에 고정");

        // 📁 폴더
        SetButtonColors(_folderButton, FolderBack, FolderBorder);

        // 📋 복사
        var copyOn = !_treeView.CopyDisabled;
        _copyLockButton.Text = copyOn ? "📋" : "🔒";
        SetButtonColors(_copyLockButton, copyOn ? CopyOnBack : CopyOffBack, copyOn ? CopyOnBorder : CopyOffBorder);
        _toolTip.SetToolTip(_copyLockButton, copyOn ? "클릭하면 복사 · 눌러서 끄기" : "복사 꺼짐 · 눌러서 켜기");

        // 🔄 새로고침: Git 주소로 연결했을 때만 켜짐
        var syncOn = QueryContent.IsRemote(_rootPath);
        _gitSyncButton.Enabled = syncOn;
        if (syncOn)
        {
            SetButtonColors(_gitSyncButton, SyncBack, SyncBorder);
        }
        else
        {
            SetButtonColors(_gitSyncButton, DisabledBack, DisabledBorder);
        }
        _toolTip.SetToolTip(_gitSyncButton, syncOn ? "새로고침" : string.Empty);

        // ✕ 닫기: 마우스를 올리면 빨갛게
        SetButtonColors(_closeButton, NeutralBack, NeutralBorder, Color.FromArgb(248, 201, 201));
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
