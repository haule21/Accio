using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Accio.Models;
using Accio.Services.Core;
using Accio.Services.OsGit;

namespace Accio.Controls;

public sealed class QueryTreeView : TreeView
{
    private static readonly Color SelectedBackColor = Color.FromArgb(51, 153, 255);
    private static readonly Color SelectedForeColor = Color.White;

    private readonly List<TreeNode> _selectedNodes = new();
    private TreeNode? _dragSourceNode;

    private IQueryTreeService? _treeService;
    private IQueryActionService? _actionService;
    private string _rootPath = string.Empty;

    public ContextMenuStrip NodeContextMenu { get; }
    private readonly ContextMenuStrip _emptyAreaMenu;
    private readonly ToolStripMenuItem _quickEditMenuItem;
    private readonly ToolStripMenuItem _revertMenuItem;
    private readonly ToolStripMenuItem _hideMenuItem;

    public bool CopyDisabled { get; set; }

    public event Action<string>? StatusMessage;

    public event Action<QueryNode>? QuickEditRequested;

    public event Action? ChangeFolderRequested;

    public event Action? ConnectRepositoryRequested;

    public string? SourceAddress { get; set; }

    public Func<string, bool>? ConfirmLargeCopy { get; set; }

    public bool UseSeparatorComments { get; set; } = true;

    public bool CopyOnDoubleClick { get; set; }

    private bool _multiSelect = true;

    public bool MultiSelect
    {
        get => _multiSelect;
        set
        {
            _multiSelect = value;
            if (!value && _selectedNodes.Count > 1)
            {
                SetSingleSelection(_selectedNodes[^1]);
                Invalidate();
            }
        }
    }

    private long _lastDoubleClickTick;

    public const long LargeCopyBytes = 1024 * 1024;

    public const int LargeCopyLines = 5000;

    [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
    private static extern int SetWindowTheme(IntPtr hWnd, string pszSubAppName, string? pszSubIdList);

    public QueryTreeView()
    {
        HideSelection = false;
        FullRowSelect = false;
        DrawMode = TreeViewDrawMode.OwnerDrawText;
        AllowDrop = true;
        LabelEdit = false;
        ShowPlusMinus = true;
        ShowRootLines = true;
        ShowLines = false;
        ImageList = TreeIcons.Create();
        Indent = ImageList.ImageSize.Width + 4;
        ItemHeight = Math.Max(ItemHeight, ImageList.ImageSize.Height + 4);
        AfterExpand += (_, e) => SetFolderIcon(e.Node, expanded: true);
        AfterCollapse += (_, e) => SetFolderIcon(e.Node, expanded: false);

        _quickEditMenuItem = new ToolStripMenuItem("간편 수정", null, OnQuickEditClicked);
        _revertMenuItem = new ToolStripMenuItem("기본으로 되돌리기", null, OnRevertClicked);
        _hideMenuItem = new ToolStripMenuItem("목록에서 숨기기", null, OnHideClicked);

        NodeContextMenu = new ContextMenuStrip();
        var copyMenuItem = new ToolStripMenuItem("📋 복사", null, (_, _) => CopySelectionToClipboard()) { ShortcutKeyDisplayString = "Ctrl+C" };
        NodeContextMenu.Items.Add(copyMenuItem);
        NodeContextMenu.Items.Add(new ToolStripSeparator());
        NodeContextMenu.Items.Add(_quickEditMenuItem);
        NodeContextMenu.Items.Add(_revertMenuItem);
        NodeContextMenu.Items.Add(new ToolStripSeparator());
        NodeContextMenu.Items.Add(_hideMenuItem);
        NodeContextMenu.Items.Add(new ToolStripSeparator());
        NodeContextMenu.Items.Add("📂 모두 펼치기", null, (_, _) => ExpandAllFolders());
        NodeContextMenu.Items.Add("📁 모두 닫기", null, (_, _) => CollapseAllFolders());
        NodeContextMenu.Opening += (_, e) =>
        {
            copyMenuItem.Enabled = _selectedNodes.Any(n => !GetNode(n).IsDirectory);
            if (_selectedNodes.Count == 0 || GetNode(_selectedNodes[0]).IsDirectory)
            {
                _quickEditMenuItem.Enabled = _selectedNodes.Count == 1 && !GetNode(_selectedNodes[0]).IsDirectory;
                _revertMenuItem.Enabled = _quickEditMenuItem.Enabled;
            }
            else
            {
                _quickEditMenuItem.Enabled = _selectedNodes.Count == 1;
                _revertMenuItem.Enabled = _selectedNodes.Count == 1;
            }

            _hideMenuItem.Enabled = _selectedNodes.Count >= 1;

            if (QueryContent.IsRemote(_rootPath))
            {
                _quickEditMenuItem.Enabled = false;
                _revertMenuItem.Enabled = false;
            }
        };

        _emptyAreaMenu = new ContextMenuStrip();
        var openRootItem = new ToolStripMenuItem("📂 탐색기에서 열기", null, (_, _) => OpenRoot());
        _emptyAreaMenu.Items.Add(openRootItem);
        _emptyAreaMenu.Items.Add(new ToolStripSeparator());
        _emptyAreaMenu.Items.Add("📂 폴더 선택", null, (_, _) => ChangeFolderRequested?.Invoke());
        _emptyAreaMenu.Items.Add("🔗 주소로 연결", null, (_, _) => ConnectRepositoryRequested?.Invoke());
        _emptyAreaMenu.Items.Add(new ToolStripSeparator());
        _emptyAreaMenu.Items.Add("📂 모두 펼치기", null, (_, _) => ExpandAllFolders());
        _emptyAreaMenu.Items.Add("📁 모두 닫기", null, (_, _) => CollapseAllFolders());
        _emptyAreaMenu.Opening += (_, _) =>
            openRootItem.Text = string.IsNullOrWhiteSpace(SourceAddress) ? "📂 탐색기에서 열기" : "🔗 주소로 이동";

        DrawNode += QueryTreeView_DrawNode;
        NodeMouseClick += QueryTreeView_NodeMouseClick;
        MouseUp += QueryTreeView_MouseUp;
        KeyDown += QueryTreeView_KeyDown;
        ItemDrag += QueryTreeView_ItemDrag;
        DragEnter += QueryTreeView_DragEnter;
        DragOver += QueryTreeView_DragOver;
        DragDrop += QueryTreeView_DragDrop;
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        try
        {
            SetWindowTheme(Handle, string.Empty, string.Empty);
        }
        catch
        {
        }
    }

    public void Initialize(IQueryTreeService treeService, IQueryActionService actionService)
    {
        _treeService = treeService;
        _actionService = actionService;
    }

    private QueryNode? _root;
    private string _filter = string.Empty;

    public bool IsFiltering => _filter.Length > 0;

    public void ReloadTree(QueryNode root, string rootPath)
    {
        if (!string.Equals(_rootPath, rootPath, StringComparison.OrdinalIgnoreCase))
        {
            _expandedPaths.Clear();
        }
        else if (!IsFiltering)
        {
            RememberExpanded(Nodes);
        }

        _rootPath = rootPath;
        _root = root;
        Rebuild();
    }

    public int ApplyFilter(string? text)
    {
        var filter = (text ?? string.Empty).Trim();
        if (filter == _filter)
        {
            return CountFiles(Nodes);
        }

        if (!IsFiltering)
        {
            RememberExpanded(Nodes);
        }

        _filter = filter;
        Rebuild();
        return CountFiles(Nodes);
    }

    public bool SelectFirstMatch()
    {
        var first = FirstFile(Nodes);
        if (first is null)
        {
            return false;
        }

        SetSingleSelection(first);
        first.EnsureVisible();
        Invalidate();
        return true;
    }

    private void Rebuild()
    {
        _selectedNodes.Clear();
        if (_root is null)
        {
            return;
        }

        var source = IsFiltering ? FilterNode(_root, _filter) : _root;
        BeginUpdate();
        try
        {
            Nodes.Clear();
            if (source is not null)
            {
                foreach (var child in source.Children)
                {
                    Nodes.Add(BuildTreeNode(child));
                }
            }

            if (IsFiltering)
            {
                ExpandAll();
            }
            else
            {
                RestoreExpanded(Nodes);
            }
            RefreshFolderIcons(Nodes);
        }
        finally
        {
            EndUpdate();
        }
    }

    internal static QueryNode? FilterNode(QueryNode node, string filter)
    {
        if (node.Name.Contains(filter, StringComparison.OrdinalIgnoreCase) && node.RelativePath.Length > 0)
        {
            return node;
        }

        var children = node.Children
            .Select(child => FilterNode(child, filter))
            .Where(child => child is not null)
            .Select(child => child!)
            .ToList();

        if (children.Count == 0 && node.RelativePath.Length > 0)
        {
            return null;
        }

        return new QueryNode
        {
            Name = node.Name,
            RelativePath = node.RelativePath,
            FullPath = node.FullPath,
            IsDirectory = node.IsDirectory,
            Children = children,
        };
    }

    private static int CountFiles(TreeNodeCollection nodes)
    {
        var count = 0;
        foreach (TreeNode node in nodes)
        {
            count += GetNode(node).IsDirectory ? CountFiles(node.Nodes) : 1;
        }
        return count;
    }

    private static TreeNode? FirstFile(TreeNodeCollection nodes)
    {
        foreach (TreeNode node in nodes)
        {
            if (!GetNode(node).IsDirectory)
            {
                return node;
            }

            var inner = FirstFile(node.Nodes);
            if (inner is not null)
            {
                return inner;
            }
        }
        return null;
    }

    public void ExpandAllFolders()
    {
        BeginUpdate();
        try
        {
            ExpandAll();
            RefreshFolderIcons(Nodes);
        }
        finally
        {
            EndUpdate();
        }
    }

    public void CollapseAllFolders()
    {
        BeginUpdate();
        try
        {
            CollapseAll();
            RefreshFolderIcons(Nodes);
        }
        finally
        {
            EndUpdate();
        }
    }

    private static void RefreshFolderIcons(TreeNodeCollection nodes)
    {
        foreach (TreeNode node in nodes)
        {
            SetFolderIcon(node, node.IsExpanded);
            RefreshFolderIcons(node.Nodes);
        }
    }

    private readonly HashSet<string> _expandedPaths = new(StringComparer.Ordinal);

    private void RememberExpanded(TreeNodeCollection nodes)
    {
        foreach (TreeNode node in nodes)
        {
            var queryNode = GetNode(node);
            if (!queryNode.IsDirectory)
            {
                continue;
            }

            if (node.IsExpanded)
            {
                _expandedPaths.Add(queryNode.RelativePath);
            }
            else
            {
                _expandedPaths.Remove(queryNode.RelativePath);
            }
            RememberExpanded(node.Nodes);
        }
    }

    private void RestoreExpanded(TreeNodeCollection nodes)
    {
        foreach (TreeNode node in nodes)
        {
            var queryNode = GetNode(node);
            if (!queryNode.IsDirectory)
            {
                continue;
            }

            if (_expandedPaths.Contains(queryNode.RelativePath))
            {
                node.Expand();
            }
            RestoreExpanded(node.Nodes);
        }
    }

    private static TreeNode BuildTreeNode(QueryNode queryNode)
    {
        var icon = queryNode.IsDirectory ? TreeIcons.FolderClosed : TreeIcons.ForFile(queryNode.Name);
        var node = new TreeNode(queryNode.Name) { Tag = queryNode, ImageKey = icon, SelectedImageKey = icon };
        foreach (var child in queryNode.Children)
        {
            node.Nodes.Add(BuildTreeNode(child));
        }
        return node;
    }

    private static void SetFolderIcon(TreeNode? node, bool expanded)
    {
        if (node?.Tag is QueryNode { IsDirectory: true })
        {
            var icon = expanded ? TreeIcons.FolderOpen : TreeIcons.FolderClosed;
            node.ImageKey = icon;
            node.SelectedImageKey = icon;
        }
    }

    private const int WmLButtonDblClk = 0x0203;
    private const int WmLButtonDown = 0x0201;

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WmLButtonDblClk)
        {
            m.Msg = WmLButtonDown;
            _lastDoubleClickTick = Environment.TickCount64;
        }
        base.WndProc(ref m);
    }

    private static QueryNode GetNode(TreeNode treeNode) => (QueryNode)treeNode.Tag!;

    private void QueryTreeView_NodeMouseClick(object? sender, TreeNodeMouseClickEventArgs e)
    {
        if (e.Button != MouseButtons.Left)
        {
            if (!_selectedNodes.Contains(e.Node))
            {
                SetSingleSelection(e.Node);
            }
            return;
        }

        if (HitTest(e.Location).Location == TreeViewHitTestLocations.PlusMinus)
        {
            return;
        }

        var isDouble = Environment.TickCount64 - _lastDoubleClickTick < SystemInformation.DoubleClickTime;
        _lastDoubleClickTick = 0;
        bool ctrl = MultiSelect && (ModifierKeys & Keys.Control) == Keys.Control;
        bool shift = MultiSelect && (ModifierKeys & Keys.Shift) == Keys.Shift;

        if (isDouble)
        {
            if (!_selectedNodes.Contains(e.Node))
            {
                SetSingleSelection(e.Node);
            }
        }
        else if (ctrl)
        {
            ToggleSelection(e.Node);
        }
        else if (shift && _selectedNodes.Count > 0)
        {
            SelectRange(_selectedNodes[^1], e.Node);
        }
        else
        {
            var keepGroup = CopyOnDoubleClick && _selectedNodes.Count > 1 && _selectedNodes.Contains(e.Node);
            if (!keepGroup)
            {
                SetSingleSelection(e.Node);
            }
            if (GetNode(e.Node).IsDirectory)
            {
                e.Node.Toggle();
            }
        }

        Invalidate();

        var shouldCopy = CopyOnDoubleClick ? isDouble : !isDouble;
        if (shouldCopy && !CopyDisabled && _selectedNodes.Count > 0)
        {
            CopySelectionToClipboard();
        }
    }

    private void QueryTreeView_KeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Enter || (e.Control && e.KeyCode == Keys.C))
        {
            if (_selectedNodes.Count == 0 && SelectedNode is not null)
            {
                SetSingleSelection(SelectedNode);
            }
            CopySelectionToClipboard();
            e.Handled = true;
            e.SuppressKeyPress = true;
        }
    }

    private void QueryTreeView_MouseUp(object? sender, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Right)
        {
            return;
        }

        var hit = HitTest(e.Location);
        if (hit.Node is not null)
        {
            NodeContextMenu.Show(this, e.Location);
        }
        else
        {
            _emptyAreaMenu.Show(this, e.Location);
        }
    }

    private void OpenRoot()
    {
        if (!string.IsNullOrWhiteSpace(SourceAddress))
        {
            try
            {
                var address = SourceAddress.Trim();
                var psi = !RemoteSources.IsRemote(address) && CloudLinks.GetKind(address) == CloudLinkKind.None
                    ? new ProcessStartInfo("explorer.exe", $"\"{address}\"")
                    : new ProcessStartInfo(address);
                psi.UseShellExecute = true;
                Process.Start(psi);
            }
            catch
            {
                StatusMessage?.Invoke("주소를 열지 못했어요");
            }
            return;
        }

        if (string.IsNullOrEmpty(_rootPath) || PathProbe.DirectoryExists(_rootPath) != true)
        {
            StatusMessage?.Invoke("폴더가 아직 선택되지 않았습니다");
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo("explorer.exe", $"\"{_rootPath}\"") { UseShellExecute = true });
        }
        catch
        {
            StatusMessage?.Invoke("탐색기를 여는 데 실패했습니다");
        }
    }

    private void SetSingleSelection(TreeNode node)
    {
        _selectedNodes.Clear();
        _selectedNodes.Add(node);
    }

    private void ToggleSelection(TreeNode node)
    {
        if (_selectedNodes.Contains(node))
        {
            _selectedNodes.Remove(node);
        }
        else
        {
            _selectedNodes.Add(node);
        }
    }

    private void SelectRange(TreeNode from, TreeNode to)
    {
        var siblings = (from.Parent?.Nodes ?? Nodes).Cast<TreeNode>().ToList();
        int i1 = siblings.IndexOf(from);
        int i2 = siblings.IndexOf(to);
        if (i1 < 0 || i2 < 0)
        {
            _selectedNodes.Add(to);
            return;
        }

        int lo = Math.Min(i1, i2);
        int hi = Math.Max(i1, i2);
        _selectedNodes.Clear();
        for (int i = lo; i <= hi; i++)
        {
            _selectedNodes.Add(siblings[i]);
        }
    }

    private void CopySelectionToClipboard()
    {
        if (_actionService is null)
        {
            return;
        }

        var fullPaths = _selectedNodes
            .Select(GetNode)
            .Where(n => !n.IsDirectory)
            .Select(n => n.FullPath)
            .ToList();

        if (fullPaths.Count == 0)
        {
            return;
        }

        var knownBytes = LocalSize(fullPaths);
        var confirmed = false;
        if (knownBytes > LargeCopyBytes)
        {
            if (!AskLargeCopy($"선택한 파일이 커요 ({FormatSize(knownBytes)}).\n복사하는 동안 잠시 멈출 수 있어요.\n\n그래도 복사할까요?"))
            {
                return;
            }
            confirmed = true;
        }

        string combined;
        try
        {
            combined = _actionService.BuildCombinedQuery(fullPaths, _rootPath, UseSeparatorComments);
        }
        catch (Exception ex) when (ex is InvalidOperationException or IOException or UnauthorizedAccessException or NotSupportedException or System.Text.DecoderFallbackException or ArgumentException)
        {
            StatusMessage?.Invoke("⚠ 읽기 실패: " + ex.Message);
            return;
        }

        if (!confirmed)
        {
            var lines = CountLines(combined);
            var bytes = System.Text.Encoding.UTF8.GetByteCount(combined);
            if ((lines > LargeCopyLines || bytes > LargeCopyBytes)
                && !AskLargeCopy($"선택한 내용이 길어요 ({lines:N0}줄 · {FormatSize(bytes)}).\n\n그래도 복사할까요?"))
            {
                return;
            }
        }

        _actionService.CopyToClipboard(combined);
        StatusMessage?.Invoke(fullPaths.Count == 1 ? "✅ 클립보드에 복사됨" : $"✅ {fullPaths.Count}개 항목이 클립보드에 복사됨");
    }

    private void QueryTreeView_DrawNode(object? sender, DrawTreeNodeEventArgs e)
    {
        bool isSelected = _selectedNodes.Contains(e.Node!);
        var backColor = isSelected ? SelectedBackColor : BackColor;
        var foreColor = isSelected ? SelectedForeColor : ForeColor;

        using var backBrush = new SolidBrush(backColor);
        e.Graphics.FillRectangle(backBrush, e.Bounds);
        TextRenderer.DrawText(e.Graphics, e.Node!.Text, Font, e.Bounds, foreColor, TextFormatFlags.VerticalCenter | TextFormatFlags.Left);
    }

    private bool AskLargeCopy(string message)
    {
        if (ConfirmLargeCopy is null || ConfirmLargeCopy(message))
        {
            return true;
        }

        StatusMessage?.Invoke("복사 취소됨");
        return false;
    }

    private static long LocalSize(IEnumerable<string> fullPaths)
    {
        long total = 0;
        foreach (var path in fullPaths)
        {
            if (QueryContent.IsRemote(path))
            {
                continue;
            }

            try
            {
                total += new FileInfo(path).Length;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
            {
            }
        }
        return total;
    }

    internal static int CountLines(string text)
    {
        if (text.Length == 0)
        {
            return 0;
        }

        var count = 1;
        foreach (var c in text)
        {
            if (c == '\n')
            {
                count++;
            }
        }
        return text.EndsWith('\n') ? count - 1 : count;
    }

    internal static string FormatSize(long bytes) => bytes >= 1024 * 1024
        ? $"{bytes / 1024d / 1024d:0.#} MB"
        : $"{bytes / 1024d:0.#} KB";

    private void QueryTreeView_ItemDrag(object? sender, ItemDragEventArgs e)
    {
        if (IsFiltering)
        {
            StatusMessage?.Invoke("검색 중에는 순서를 바꿀 수 없어요");
            return;
        }

        if (e.Item is TreeNode node)
        {
            _dragSourceNode = node;
            DoDragDrop(node, DragDropEffects.Move);
        }
    }

    private void QueryTreeView_DragEnter(object? sender, DragEventArgs e)
    {
        e.Effect = e.Data?.GetDataPresent(typeof(TreeNode)) == true ? DragDropEffects.Move : DragDropEffects.None;
    }

    private void QueryTreeView_DragOver(object? sender, DragEventArgs e)
    {
        var targetPoint = PointToClient(new Point(e.X, e.Y));
        var targetNode = GetNodeAt(targetPoint);
        e.Effect = targetNode is not null && _dragSourceNode is not null ? DragDropEffects.Move : DragDropEffects.None;
        if (targetNode is not null)
        {
            SelectedNode = targetNode;
        }
    }

    private void QueryTreeView_DragDrop(object? sender, DragEventArgs e)
    {
        if (_dragSourceNode is null || e.Data is null || !e.Data.GetDataPresent(typeof(TreeNode)))
        {
            return;
        }

        var targetPoint = PointToClient(new Point(e.X, e.Y));
        var targetNode = GetNodeAt(targetPoint);
        if (targetNode is null || targetNode == _dragSourceNode || IsDescendant(_dragSourceNode, targetNode))
        {
            _dragSourceNode = null;
            return;
        }

        var sourceNode = _dragSourceNode;
        _dragSourceNode = null;

        var newParentCollection = targetNode.Parent?.Nodes ?? Nodes;
        var oldParentCollection = sourceNode.Parent?.Nodes ?? Nodes;

        string? newParentRelPath = (targetNode.Parent?.Tag as QueryNode)?.RelativePath;
        string? oldParentRelPath = (sourceNode.Parent?.Tag as QueryNode)?.RelativePath;

        if (newParentCollection != oldParentCollection)
        {
            return;
        }

        int targetIndex = newParentCollection.IndexOf(targetNode);
        oldParentCollection.Remove(sourceNode);
        newParentCollection.Insert(targetIndex, sourceNode);

        _selectedNodes.Clear();
        _selectedNodes.Add(sourceNode);
        Invalidate();

        var orderedNames = newParentCollection.Cast<TreeNode>().Select(n => GetNode(n).Name).ToList();
        _treeService?.SaveCustomOrder(newParentRelPath ?? string.Empty, orderedNames);
    }

    private static bool IsDescendant(TreeNode candidateAncestor, TreeNode node)
    {
        var current = node.Parent;
        while (current is not null)
        {
            if (current == candidateAncestor)
            {
                return true;
            }
            current = current.Parent;
        }
        return false;
    }

    private void OnQuickEditClicked(object? sender, EventArgs e)
    {
        if (_selectedNodes.Count != 1)
        {
            return;
        }

        var node = GetNode(_selectedNodes[0]);
        if (node.IsDirectory)
        {
            return;
        }

        QuickEditRequested?.Invoke(node);
    }

    private async void OnRevertClicked(object? sender, EventArgs e)
    {
        if (_actionService is null || _selectedNodes.Count != 1)
        {
            return;
        }

        var node = GetNode(_selectedNodes[0]);
        if (node.IsDirectory)
        {
            return;
        }

        var (success, message) = await _actionService.RevertFileAsync(node.FullPath);
        StatusMessage?.Invoke(message);
    }

    private void OnHideClicked(object? sender, EventArgs e)
    {
        if (_treeService is null || _selectedNodes.Count == 0)
        {
            return;
        }

        var toRemove = _selectedNodes.ToList();
        foreach (var treeNode in toRemove)
        {
            var node = GetNode(treeNode);
            _treeService.HidePath(node.RelativePath);
        }

        foreach (var treeNode in toRemove)
        {
            (treeNode.Parent?.Nodes ?? Nodes).Remove(treeNode);
        }

        _selectedNodes.Clear();
        Invalidate();

        StatusMessage?.Invoke(toRemove.Count == 1 ? "목록에서 숨김 처리됨" : $"{toRemove.Count}개 항목이 숨김 처리됨");
    }
}
