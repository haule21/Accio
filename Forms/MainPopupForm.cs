using System;
using System.Drawing;
using System.Windows.Forms;
using Accio.Controls;
using Accio.Models;
using Accio.Services.Core;
using Accio.Services.OsGit;

namespace Accio.Forms;

/// <summary>
/// 트레이 상주형 소형 팝업 메인 창.
/// 헤더(핀 고정/해제, 폴더 선택, Git 동기화, 닫기)와 QueryTreeView를 호스팅한다.
/// 비즈니스 로직은 전부 IQueryTreeService / IQueryActionService에 위임한다.
/// </summary>
public sealed class MainPopupForm : Form
{
    private readonly IQueryTreeService _treeService;
    private readonly IQueryActionService _actionService;

    private readonly NotifyIcon _notifyIcon;
    private readonly ContextMenuStrip _trayMenu;

    private readonly Panel _headerPanel;
    private readonly Button _pinButton;
    private readonly Button _folderButton;
    private readonly Button _gitSyncButton;
    private readonly Button _closeButton;
    private readonly Label _statusLabel;
    private readonly QueryTreeView _treeView;
    private readonly System.Windows.Forms.Timer _statusClearTimer;

    private string _rootPath = string.Empty;
    private bool _isExiting;

    public MainPopupForm(IQueryTreeService treeService, IQueryActionService actionService)
    {
        _treeService = treeService ?? throw new ArgumentNullException(nameof(treeService));
        _actionService = actionService ?? throw new ArgumentNullException(nameof(actionService));

        Text = "Accio";
        FormBorderStyle = FormBorderStyle.FixedToolWindow;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        Width = 360;
        Height = 480;

        _headerPanel = new Panel { Dock = DockStyle.Top, Height = 36 };
        _pinButton = new Button { Text = "📌", Width = 32, Dock = DockStyle.Left };
        _folderButton = new Button { Text = "📁", Width = 32, Dock = DockStyle.Left };
        _gitSyncButton = new Button { Text = "🔄", Width = 32, Dock = DockStyle.Left };
        _closeButton = new Button { Text = "✕", Width = 32, Dock = DockStyle.Right };

        _pinButton.Click += PinButton_Click;
        _folderButton.Click += FolderButton_Click;
        _gitSyncButton.Click += GitSyncButton_Click;
        _closeButton.Click += (_, _) => HideToTray();

        // Dock.Left 컨트롤은 추가 역순으로 배치되므로 순서에 유의
        _headerPanel.Controls.Add(_closeButton);
        _headerPanel.Controls.Add(_gitSyncButton);
        _headerPanel.Controls.Add(_folderButton);
        _headerPanel.Controls.Add(_pinButton);

        _statusLabel = new Label
        {
            Dock = DockStyle.Bottom,
            Height = 22,
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(6, 0, 0, 0),
            Text = string.Empty,
        };

        _treeView = new QueryTreeView { Dock = DockStyle.Fill };
        _treeView.Initialize(_treeService, _actionService);
        _treeView.StatusMessage += OnTreeStatusMessage;
        _treeView.QuickEditRequested += OnQuickEditRequested;

        Controls.Add(_treeView);
        Controls.Add(_statusLabel);
        Controls.Add(_headerPanel);

        _statusClearTimer = new System.Windows.Forms.Timer { Interval = 2500 };
        _statusClearTimer.Tick += (_, _) =>
        {
            _statusLabel.Text = string.Empty;
            _statusClearTimer.Stop();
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
        TopMost = state.IsPinned;
        UpdatePinButtonAppearance();

        if (state.WindowBounds is { } wb && wb.Width > 0 && wb.Height > 0)
        {
            Bounds = new Rectangle(wb.X, wb.Y, wb.Width, wb.Height);
        }

        if (!string.IsNullOrEmpty(_rootPath))
        {
            ReloadTree();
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
        using var dialog = new FolderBrowserDialog
        {
            Description = "쿼리 루트 폴더 선택",
            SelectedPath = _rootPath,
        };

        if (dialog.ShowDialog(this) == DialogResult.OK)
        {
            _rootPath = dialog.SelectedPath;
            SaveCurrentState();
            ReloadTree();
        }
    }

    private async void GitSyncButton_Click(object? sender, EventArgs e)
    {
        if (string.IsNullOrEmpty(_rootPath))
        {
            return;
        }

        _gitSyncButton.Enabled = false;
        try
        {
            var (success, message) = await _actionService.SyncGitAsync(_rootPath);
            ShowStatus(message);
        }
        finally
        {
            _gitSyncButton.Enabled = true;
        }
    }

    private void ReloadTree()
    {
        if (string.IsNullOrEmpty(_rootPath))
        {
            return;
        }

        var root = _treeService.LoadTree(_rootPath);
        _treeView.ReloadTree(root, _rootPath);
    }

    private void OnTreeChanged()
    {
        if (InvokeRequired)
        {
            BeginInvoke(new Action(OnTreeChanged));
            return;
        }

        ReloadTree();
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
            _notifyIcon.Dispose();
            _statusClearTimer.Dispose();
        }
        base.Dispose(disposing);
    }
}
