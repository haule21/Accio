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

/// <summary>
/// 쿼리 트리를 표시하고, 클릭 복사 / 다중 선택 / 드래그 앤 드롭 순서 변경 /
/// 우클릭 메뉴(간편 수정, 되돌리기, 숨기기)를 제공하는 컨트롤.
/// 실제 파일 조작은 <see cref="IQueryTreeService"/>, <see cref="IQueryActionService"/>를 통해서만 수행한다.
/// </summary>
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

    /// <summary>
    /// 켜져 있으면 항목을 클릭해도 클립보드에 복사하지 않는다 (훑어보기 전용 모드).
    /// </summary>
    public bool CopyDisabled { get; set; }

    /// <summary>
    /// 상태바 등에 짧은 피드백 메시지를 표시하기 위한 이벤트. (예: "복사됨")
    /// </summary>
    public event Action<string>? StatusMessage;

    /// <summary>
    /// 사용자가 우클릭 메뉴에서 "간편 수정"을 선택했을 때 발생. MainPopupForm이 QuickEditForm을 띄운다.
    /// </summary>
    public event Action<QueryNode>? QuickEditRequested;

    /// <summary>
    /// 빈 공간 우클릭 메뉴에서 "다른 폴더 선택..."을 눌렀을 때 발생. MainPopupForm이 폴더 선택 다이얼로그를 띄운다.
    /// </summary>
    public event Action? ChangeFolderRequested;

    /// <summary>빈 공간 우클릭 메뉴에서 "주소로 연결"을 눌렀을 때 발생.</summary>
    public event Action? ConnectRepositoryRequested;

    /// <summary>"주소로 연결"로 입력한 원래 주소. 있으면 빈 공간 메뉴에 "주소로 이동"이 나온다.</summary>
    public string? SourceAddress { get; set; }

    [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
    private static extern int SetWindowTheme(IntPtr hWnd, string pszSubAppName, string? pszSubIdList);

    public QueryTreeView()
    {
        HideSelection = false;
        FullRowSelect = false;
        DrawMode = TreeViewDrawMode.OwnerDrawText;
        AllowDrop = true;
        LabelEdit = false;

        _quickEditMenuItem = new ToolStripMenuItem("간편 수정", null, OnQuickEditClicked);
        _revertMenuItem = new ToolStripMenuItem("기본으로 되돌리기", null, OnRevertClicked);
        _hideMenuItem = new ToolStripMenuItem("목록에서 숨기기", null, OnHideClicked);

        NodeContextMenu = new ContextMenuStrip();
        NodeContextMenu.Items.Add(_quickEditMenuItem);
        NodeContextMenu.Items.Add(_revertMenuItem);
        NodeContextMenu.Items.Add(new ToolStripSeparator());
        NodeContextMenu.Items.Add(_hideMenuItem);
        NodeContextMenu.Opening += (_, e) =>
        {
            if (_selectedNodes.Count == 0 || GetNode(_selectedNodes[0]).IsDirectory)
            {
                // 폴더이거나 선택이 없으면 되돌리기/간편수정은 비활성화
                _quickEditMenuItem.Enabled = _selectedNodes.Count == 1 && !GetNode(_selectedNodes[0]).IsDirectory;
                _revertMenuItem.Enabled = _quickEditMenuItem.Enabled;
            }
            else
            {
                _quickEditMenuItem.Enabled = _selectedNodes.Count == 1;
                _revertMenuItem.Enabled = _selectedNodes.Count == 1;
            }

            _hideMenuItem.Enabled = _selectedNodes.Count >= 1;

            // 원격 Git 주소에서 읽어온 항목은 읽기 전용 (수정/되돌리기 불가).
            if (QueryContent.IsRemote(_rootPath))
            {
                _quickEditMenuItem.Enabled = false;
                _revertMenuItem.Enabled = false;
            }
        };

        // 빈 공간(항목이 없는 영역) 우클릭 메뉴.
        // 주소로 연결한 경우에는 "탐색기에서 열기" 대신 "주소로 이동"을 보여준다.
        _emptyAreaMenu = new ContextMenuStrip();
        var openRootItem = new ToolStripMenuItem("📂 탐색기에서 열기", null, (_, _) => OpenRoot());
        _emptyAreaMenu.Items.Add(openRootItem);
        _emptyAreaMenu.Items.Add(new ToolStripSeparator());
        _emptyAreaMenu.Items.Add("📂 폴더 선택", null, (_, _) => ChangeFolderRequested?.Invoke());
        _emptyAreaMenu.Items.Add("🔗 주소로 연결", null, (_, _) => ConnectRepositoryRequested?.Invoke());
        _emptyAreaMenu.Opening += (_, _) =>
            openRootItem.Text = string.IsNullOrWhiteSpace(SourceAddress) ? "📂 탐색기에서 열기" : "🔗 주소로 이동";

        // 기본 ContextMenuStrip은 지정하지 않고, MouseUp에서 클릭 위치에 따라 두 메뉴 중 하나를 직접 띄운다.

        DrawNode += QueryTreeView_DrawNode;
        NodeMouseClick += QueryTreeView_NodeMouseClick;
        MouseUp += QueryTreeView_MouseUp;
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
            // 클래식 +/- 박스 대신 탐색기 스타일 쉐브론(화살표) 아이콘을 사용해 더 직관적으로 보이게 한다.
            SetWindowTheme(Handle, "explorer", null);
        }
        catch
        {
            // 테마 적용 실패는 무시한다 (순수 시각적 개선일 뿐 기능에는 영향 없음).
        }
    }

    /// <summary>
    /// 서비스 주입. MainPopupForm 생성 시 1회 호출한다.
    /// </summary>
    public void Initialize(IQueryTreeService treeService, IQueryActionService actionService)
    {
        _treeService = treeService;
        _actionService = actionService;
    }

    /// <summary>
    /// 주어진 루트 노드로 트리를 다시 그린다. (IQueryTreeService.LoadTree 결과를 그대로 전달)
    /// </summary>
    public void ReloadTree(QueryNode root, string rootPath)
    {
        _rootPath = rootPath;
        _selectedNodes.Clear();

        BeginUpdate();
        try
        {
            Nodes.Clear();
            foreach (var child in root.Children)
            {
                Nodes.Add(BuildTreeNode(child));
            }
            ExpandAll();
        }
        finally
        {
            EndUpdate();
        }
    }

    private static TreeNode BuildTreeNode(QueryNode queryNode)
    {
        var node = new TreeNode(queryNode.Name) { Tag = queryNode };
        foreach (var child in queryNode.Children)
        {
            node.Nodes.Add(BuildTreeNode(child));
        }
        return node;
    }

    private static QueryNode GetNode(TreeNode treeNode) => (QueryNode)treeNode.Tag!;

    // ----- 다중 선택 / 클릭 복사 -----

    private void QueryTreeView_NodeMouseClick(object? sender, TreeNodeMouseClickEventArgs e)
    {
        if (e.Button != MouseButtons.Left)
        {
            // 우클릭 시 선택이 비어있으면 해당 노드를 단일 선택 처리
            if (!_selectedNodes.Contains(e.Node))
            {
                SetSingleSelection(e.Node);
            }
            return;
        }

        bool ctrl = (ModifierKeys & Keys.Control) == Keys.Control;
        bool shift = (ModifierKeys & Keys.Shift) == Keys.Shift;

        if (ctrl)
        {
            ToggleSelection(e.Node);
        }
        else if (shift && _selectedNodes.Count > 0)
        {
            SelectRange(_selectedNodes[^1], e.Node);
        }
        else
        {
            SetSingleSelection(e.Node);
        }

        Invalidate();

        if (!CopyDisabled && _selectedNodes.Count > 0)
        {
            CopySelectionToClipboard();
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
            // 주소로 이동: 웹 주소는 브라우저, 드라이브/네트워크 경로는 탐색기로 연다.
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

        string combined;
        try
        {
            combined = _actionService.BuildCombinedQuery(fullPaths, _rootPath);
        }
        catch (Exception ex) when (ex is InvalidOperationException or IOException or UnauthorizedAccessException)
        {
            StatusMessage?.Invoke("⚠ 읽기 실패: " + ex.Message);
            return;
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

    // ----- 드래그 앤 드롭 순서 변경 -----

    private void QueryTreeView_ItemDrag(object? sender, ItemDragEventArgs e)
    {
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

        // 같은 부모 하위에서 targetNode 바로 앞으로 이동 (하위 트리는 TreeNode.Clone을 통해 함께 이동됨)
        var newParentCollection = targetNode.Parent?.Nodes ?? Nodes;
        var oldParentCollection = sourceNode.Parent?.Nodes ?? Nodes;

        string? newParentRelPath = (targetNode.Parent?.Tag as QueryNode)?.RelativePath;
        string? oldParentRelPath = (sourceNode.Parent?.Tag as QueryNode)?.RelativePath;

        if (newParentCollection != oldParentCollection)
        {
            // 서로 다른 폴더로의 이동은 이번 버전에서는 지원하지 않음(동일 부모 내 순서 변경만 처리)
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

    // ----- 우클릭 메뉴 -----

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

        // HidePath는 state.json(메타데이터)만 바꿀 뿐 파일시스템 이벤트를 일으키지 않으므로
        // FileSystemWatcher 기반의 TreeChanged가 발생하지 않는다. 그래서 트리를 다시 로드하지 않고
        // 지금 선택된 노드를 화면에서 즉시 제거해야 "숨기기"가 바로 반영된다.
        foreach (var treeNode in toRemove)
        {
            (treeNode.Parent?.Nodes ?? Nodes).Remove(treeNode);
        }

        _selectedNodes.Clear();
        Invalidate();

        StatusMessage?.Invoke(toRemove.Count == 1 ? "목록에서 숨김 처리됨" : $"{toRemove.Count}개 항목이 숨김 처리됨");
    }
}
