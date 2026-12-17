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

public sealed class MainPopupForm : Form
{
    private readonly IQueryTreeService _treeService;
    private readonly IQueryActionService _actionService;

    private readonly NotifyIcon _notifyIcon;
    private readonly ContextMenuStrip _trayMenu;
    private readonly ContextMenuStrip _folderMenu;

    private readonly Panel _headerPanel;
    private readonly Panel _titlePanel;

    private static readonly Color TitleBack = Color.FromArgb(84, 24, 140);
    private readonly Button _pinButton;
    private readonly Button _folderButton;
    private readonly Button _gitSyncButton;
    private readonly Button _copyLockButton;
    private readonly Button _settingsButton;
    private readonly ToolTip _toolTip;
    private readonly Label _statusLabel;
    private readonly QueryTreeView _treeView;
    private readonly TextBox _searchBox;
    private readonly System.Windows.Forms.Timer _searchTimer = new() { Interval = 200 };
    private readonly System.Windows.Forms.Timer _statusClearTimer;
    private readonly System.Windows.Forms.Timer _statusFlashTimer;
    private Font? _statusRegularFont;
    private Font? _statusBoldFont;
    private readonly Color _statusLabelDefaultBackColor = SystemColors.Control;
    private static readonly Color CopyFlashColor = Color.FromArgb(198, 239, 206);

    private const int ResizeBorderThickness = 4;

    private string _rootPath = string.Empty;

    private string? _sourceAddress;
    private bool _isExiting;
    private bool _disabledTipShown;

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
        Icon = AppIcon.Load(SystemInformation.IconSize);
        FormBorderStyle = FormBorderStyle.None;
        MaximizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        Width = 360;
        Height = 480;
        MinimumSize = new Size(260, 220);
        Padding = new Padding(ResizeBorderThickness);
        BackColor = Color.FromArgb(70, 70, 76);

        _toolTip = new ToolTip { AutoPopDelay = 6000, InitialDelay = 300, ReshowDelay = 100 };

        _titlePanel = CreateTitleBar();

        _headerPanel = new Panel { Dock = DockStyle.Top, Height = 36, BackColor = SystemColors.ControlLight };
        _pinButton = CreateHeaderButton("📌", DockStyle.Left);
        _folderButton = CreateHeaderButton("📁", DockStyle.Left);
        _gitSyncButton = CreateHeaderButton("🔄", DockStyle.Left);
        _copyLockButton = CreateHeaderButton("📋", DockStyle.Left);
        _settingsButton = CreateHeaderButton("⚙", DockStyle.Right);
        _settingsButton.Click += (_, _) => OpenSettings();

        _pinButton.Click += PinButton_Click;
        _folderMenu = new ContextMenuStrip();
        _folderMenu.Items.Add("📂 폴더 선택", null, (_, _) => SelectLocalFolder());
        _folderMenu.Items.Add("🔗 주소로 연결", null, (_, _) => ConnectSource());
        _folderButton.Click += FolderButton_Click;
        _gitSyncButton.Click += GitSyncButton_Click;
        _copyLockButton.Click += CopyLockButton_Click;

        _toolTip.SetToolTip(_folderButton, "폴더 열기 · 주소로 연결");
        _toolTip.SetToolTip(_settingsButton, "설정");

        _headerPanel.Controls.Add(_settingsButton);
        _headerPanel.Controls.Add(_gitSyncButton);
        _headerPanel.Controls.Add(_copyLockButton);
        _headerPanel.Controls.Add(_folderButton);
        _headerPanel.Controls.Add(_pinButton);

        _headerPanel.MouseDown += HeaderPanel_MouseDown;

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
        _treeView.ConfirmLargeCopy = message => ShowOnTop(() => MessageBox.Show(this, message, "큰 파일 복사", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2)) == DialogResult.Yes;
        _treeView.StatusMessage += OnTreeStatusMessage;
        _treeView.QuickEditRequested += OnQuickEditRequested;
        _treeView.ChangeFolderRequested += SelectLocalFolder;
        _treeView.ConnectRepositoryRequested += ConnectSource;

        Controls.Add(_treeView);
        Controls.Add(_statusLabel);
        _searchBox = new TextBox();
        Controls.Add(CreateSearchBar(_searchBox));
        Controls.Add(_headerPanel);
        Controls.Add(_titlePanel);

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
            Icon = AppIcon.Load(SystemInformation.SmallIconSize),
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
        ApplySettings(state.Settings ?? new CopySettings());

        var saved = state.WindowBounds is { } wb && wb.Width > 0 && wb.Height > 0
            ? new Rectangle(wb.X, wb.Y, wb.Width, wb.Height)
            : Rectangle.Empty;
        Bounds = IsVisibleOnAnyScreen(saved) ? saved : CenteredOnPrimaryScreen(Size);

        UpdateHeaderButtons();
        if (!string.IsNullOrEmpty(_rootPath))
        {
            _ = ReloadTreeAsync(showErrorDialog: false);
        }
        else
        {
            OnTreeStatusMessage("📁 버튼을 눌러 쿼리 폴더를 연결하세요");
        }
    }

    internal static bool IsVisibleOnAnyScreen(Rectangle bounds)
    {
        if (bounds.IsEmpty)
        {
            return false;
        }

        var titleStrip = new Rectangle(bounds.X, bounds.Y, bounds.Width, 30);
        foreach (var screen in Screen.AllScreens)
        {
            var visible = Rectangle.Intersect(screen.WorkingArea, titleStrip);
            if (visible.Width >= 80 && visible.Height >= 10)
            {
                return true;
            }
        }
        return false;
    }

    private static Rectangle CenteredOnPrimaryScreen(Size size)
    {
        var area = (Screen.PrimaryScreen ?? Screen.AllScreens[0]).WorkingArea;
        var width = Math.Min(size.Width, area.Width);
        var height = Math.Min(size.Height, area.Height);
        return new Rectangle(area.X + (area.Width - width) / 2, area.Y + (area.Height - height) / 2, width, height);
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

    private bool _trayHintShown;

    private void HideToTray()
    {
        SaveCurrentState();
        Hide();
        if (!_trayHintShown)
        {
            _trayHintShown = true;
            _notifyIcon.ShowBalloonTip(3000, "Accio", "트레이에서 계속 실행 중이에요. 아이콘을 더블클릭하면 다시 열려요.", ToolTipIcon.Info);
        }
    }

    private void RestoreFromTray()
    {
        Show();
        WindowState = FormWindowState.Normal;
        Activate();
        BringToFront();
    }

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

    private Panel CreateTitleBar()
    {
        const int iconSize = 20;
        var panel = new Panel { Dock = DockStyle.Top, Height = 30, BackColor = TitleBack, Cursor = Cursors.SizeAll };
        var picture = new PictureBox
        {
            Image = AppIcon.LoadBitmap(iconSize),
            SizeMode = PictureBoxSizeMode.Zoom,
            Size = new Size(iconSize, iconSize),
            Location = new Point(8, (panel.Height - iconSize) / 2),
            BackColor = Color.Transparent,
            Cursor = Cursors.SizeAll,
        };
        var title = new Label
        {
            Text = "Accio",
            AutoSize = true,
            ForeColor = Color.White,
            BackColor = Color.Transparent,
            Font = new Font("Segoe UI", 10f, FontStyle.Bold),
            Cursor = Cursors.SizeAll,
        };
        title.Location = new Point(picture.Right + 6, (panel.Height - title.PreferredHeight) / 2);
        var close = new Button
        {
            Text = "✕",
            Dock = DockStyle.Right,
            Width = 40,
            FlatStyle = FlatStyle.Flat,
            ForeColor = Color.White,
            BackColor = TitleBack,
            Font = new Font("Segoe UI", 10f),
            TabStop = false,
            Cursor = Cursors.Default,
        };
        close.FlatAppearance.BorderSize = 0;
        close.FlatAppearance.MouseOverBackColor = Color.FromArgb(232, 17, 35);
        close.FlatAppearance.MouseDownBackColor = Color.FromArgb(241, 112, 122);
        close.Click += (_, _) => HideToTray();
        _toolTip.SetToolTip(close, "닫기 (트레이에서 계속 실행)");
        panel.Controls.Add(close);
        panel.Controls.Add(picture);
        panel.Controls.Add(title);
        foreach (Control control in new Control[] { panel, picture, title })
        {
            control.MouseDown += HeaderPanel_MouseDown;
        }
        return panel;
    }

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

        if (ShowOnTop(() => dialog.ShowDialog(this)) == DialogResult.OK)
        {
            SetSource(dialog.SelectedPath, address: null);
            SaveCurrentState();
            _ = ReloadTreeAsync(showErrorDialog: true);
        }
    }

    private Panel CreateSearchBar(TextBox box)
    {
        var panel = new Panel { Dock = DockStyle.Top, Height = 30, Padding = new Padding(6, 4, 6, 4), BackColor = SystemColors.Window };
        box.Dock = DockStyle.Fill;
        box.BorderStyle = BorderStyle.FixedSingle;
        box.PlaceholderText = "🔍 파일 이름 검색  (Ctrl+F)";
        box.TextChanged += (_, _) =>
        {
            _searchTimer.Stop();
            _searchTimer.Start();
        };
        _searchTimer.Tick += (_, _) =>
        {
            _searchTimer.Stop();
            RunSearch();
        };
        box.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Escape)
            {
                box.Clear();
                _searchTimer.Stop();
                RunSearch();
                e.SuppressKeyPress = true;
            }
            else if (e.KeyCode is Keys.Enter or Keys.Down)
            {
                _searchTimer.Stop();
                RunSearch();
                if (_treeView.SelectFirstMatch())
                {
                    _treeView.Focus();
                }
                e.SuppressKeyPress = true;
            }
        };
        panel.Controls.Add(box);
        return panel;
    }

    private void RunSearch()
    {
        var count = _treeView.ApplyFilter(_searchBox.Text);
        if (_treeView.IsFiltering)
        {
            OnTreeStatusMessage(count > 0 ? $"🔍 {count}개 찾음 · Enter로 이동, Esc로 지우기" : "🔍 찾는 파일이 없어요");
        }
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == (Keys.Control | Keys.F))
        {
            _searchBox.Focus();
            _searchBox.SelectAll();
            return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    private void SetSource(string rootPath, string? address)
    {
        _searchBox.Clear();
        _searchTimer.Stop();
        _treeView.ApplyFilter(string.Empty);
        _rootPath = rootPath;
        _sourceAddress = address;
        _treeView.SourceAddress = address;
        UpdateHeaderButtons();
    }

    private async void ConnectSource()
    {
        using var form = new SourceInputForm(_sourceAddress ?? _rootPath);
        if (ShowOnTop(form) != DialogResult.OK)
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
                return ShowOnTop(() => dialog.ShowDialog(this)) == DialogResult.OK ? dialog.SelectedPath : null;
            }

            default:
                return QueryContent.IsRemote(address) ? address.TrimEnd('/') : Path.GetFullPath(address);
        }
    }

    private void AskOpenInBrowser(string url, string message, bool askOnly = false)
    {
        var text = askOnly ? message : message + "\n\n지금 브라우저에서 열까요?";
        if (ShowOnTop(() => MessageBox.Show(this, text, "주소로 연결", MessageBoxButtons.YesNo, MessageBoxIcon.Information)) == DialogResult.Yes)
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
                return false;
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
                ShowOnTop(() => MessageBox.Show(this, ex.Message, "불러오기 실패", MessageBoxButtons.OK, MessageBoxIcon.Warning));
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

    private void ApplySettings(CopySettings settings)
    {
        _treeView.UseSeparatorComments = settings.UseSeparatorComments;
        _treeView.CopyOnDoubleClick = settings.CopyOnDoubleClick;
        _treeView.MultiSelect = settings.MultiSelect;
    }

    private void OpenSettings()
    {
        var state = _treeService.LoadState();
        using var dialog = new SettingsForm(state.Settings ?? new CopySettings());
        if (ShowOnTop(dialog) != DialogResult.OK)
        {
            return;
        }

        state = _treeService.LoadState();
        state.Settings = dialog.Result;
        _treeService.SaveState(state);
        ApplySettings(state.Settings);
        OnTreeStatusMessage("⚙ 설정을 저장했어요");
    }

    private void UpdateHeaderButtons()
    {
        if (TopMost)
        {
            SetButtonColors(_pinButton, PinOnBack, PinOnBorder);
        }
        else
        {
            SetButtonColors(_pinButton, NeutralBack, NeutralBorder);
        }
        _toolTip.SetToolTip(_pinButton, TopMost ? "고정됨 · 눌러서 해제" : "항상 위에 고정");

        SetButtonColors(_folderButton, FolderBack, FolderBorder);

        var copyOn = !_treeView.CopyDisabled;
        _copyLockButton.Text = copyOn ? "📋" : "🔒";
        SetButtonColors(_copyLockButton, copyOn ? CopyOnBack : CopyOffBack, copyOn ? CopyOnBorder : CopyOffBorder);
        _toolTip.SetToolTip(_copyLockButton, copyOn ? "클릭하면 복사 · 눌러서 끄기" : "복사 꺼짐 · 눌러서 켜기");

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

        SetButtonColors(_settingsButton, NeutralBack, NeutralBorder);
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
        ShowOnTop(form);
    }

    private DialogResult ShowOnTop(Form dialog)
    {
        dialog.TopMost = TopMost;
        return ShowOnTop(() => dialog.ShowDialog(this));
    }

    private DialogResult ShowOnTop(Func<DialogResult> showDialog)
    {
        var pinned = TopMost;
        if (pinned)
        {
            TopMost = false;
        }

        try
        {
            return showDialog();
        }
        finally
        {
            if (pinned && !IsDisposed)
            {
                TopMost = true;
                Activate();
            }
        }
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
