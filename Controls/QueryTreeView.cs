using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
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
    private readonly ToolStripMenuItem _quickEditMenuItem;
    private readonly ToolStripMenuItem _revertMenuItem;
    private readonly ToolStripMenuItem _hideMenuItem;

    /// <summary>
    /// 상태바 등에 짧은 피드백 메시지를 표시하기 위한 이벤트. (예: "복사됨")
    /// </summary>
    public event Action<string>? StatusMessage;

    /// <summary>
    /// 사용자가 우클릭 메뉴에서 "간편 수정"을 선택했을 때 발생. MainPopupForm이 QuickEditForm을 띄운다.
    /// </summary>
    public event Action<QueryNode>? QuickEditRequested;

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
        };
        ContextMenuStrip = NodeContextMenu;

        DrawNode += QueryTreeView_DrawNode;
        NodeMouseClick += QueryTreeView_NodeMouseClick;
        ItemDrag += QueryTreeView_ItemDrag;
        DragEnter += QueryTreeView_DragEnter;
        DragOver += QueryTreeView_DragOver;
        DragDrop += QueryTreeView_DragDrop;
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

        if (_selectedNodes.Count > 0)
        {
            CopySelectionToClipboard();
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

        var combined = _actionService.BuildCombinedQuery(fullPaths, _rootPath);
        _actionService.CopyToClipboard(combined);
        StatusMessage?.Invoke(fullPaths.Count == 1 ? "복사됨" : $"{fullPaths.Count}개 항목 복사됨");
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

        foreach (var treeNode in _selectedNodes.ToList())
        {
            var node = GetNode(treeNode);
            _treeService.HidePath(node.RelativePath);
        }

        StatusMessage?.Invoke("목록에서 숨김 처리됨");
    }
}
