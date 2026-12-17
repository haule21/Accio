using System;
using System.IO;
using System.Text;
using System.Windows.Forms;
using Accio.Models;

namespace Accio.Forms;

/// <summary>
/// 선택한 쿼리 파일의 내용을 빠르게 열람/수정하기 위한 소형 다이얼로그.
/// 트리 구조/상태 관리는 담당하지 않으며, 대상 파일의 원본 인코딩을 보존하여 그대로 읽고 쓴다.
/// </summary>
public sealed class QuickEditForm : Form
{
    private readonly QueryNode _node;
    private readonly TextBox _editor;
    private readonly Button _saveButton;
    private readonly Button _cancelButton;
    private readonly Label _pathLabel;
    private Encoding _encoding = Encoding.UTF8;

    public QuickEditForm(QueryNode node)
    {
        _node = node ?? throw new ArgumentNullException(nameof(node));

        Text = $"간편 수정 - {node.Name}";
        StartPosition = FormStartPosition.CenterParent;
        Width = 560;
        Height = 420;
        MinimumSize = new System.Drawing.Size(360, 260);

        _pathLabel = new Label
        {
            Dock = DockStyle.Top,
            Height = 24,
            Text = node.RelativePath,
            AutoEllipsis = true,
            Padding = new Padding(6, 4, 6, 0),
        };

        _editor = new TextBox
        {
            Dock = DockStyle.Fill,
            Multiline = true,
            ScrollBars = ScrollBars.Both,
            AcceptsTab = true,
            AcceptsReturn = true,
            WordWrap = false,
            Font = new System.Drawing.Font("Consolas", 10f),
        };

        var buttonPanel = new Panel { Dock = DockStyle.Bottom, Height = 40 };

        _saveButton = new Button { Text = "저장", DialogResult = DialogResult.OK, Width = 80 };
        _cancelButton = new Button { Text = "취소", DialogResult = DialogResult.Cancel, Width = 80 };
        _saveButton.Click += SaveButton_Click;

        buttonPanel.Controls.Add(_saveButton);
        buttonPanel.Controls.Add(_cancelButton);
        _cancelButton.Location = new System.Drawing.Point(buttonPanel.Width - _cancelButton.Width - 8, 6);
        _saveButton.Location = new System.Drawing.Point(_cancelButton.Left - _saveButton.Width - 8, 6);
        buttonPanel.Resize += (_, _) =>
        {
            _cancelButton.Location = new System.Drawing.Point(buttonPanel.Width - _cancelButton.Width - 8, 6);
            _saveButton.Location = new System.Drawing.Point(_cancelButton.Left - _saveButton.Width - 8, 6);
        };

        AcceptButton = _saveButton;
        CancelButton = _cancelButton;

        Controls.Add(_editor);
        Controls.Add(buttonPanel);
        Controls.Add(_pathLabel);

        Load += QuickEditForm_Load;
    }

    private void QuickEditForm_Load(object? sender, EventArgs e)
    {
        try
        {
            _encoding = DetectEncoding(_node.FullPath);
            _editor.Text = File.ReadAllText(_node.FullPath, _encoding);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"파일을 읽을 수 없습니다: {ex.Message}", "간편 수정", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            _editor.Enabled = false;
            _saveButton.Enabled = false;
        }
    }

    private void SaveButton_Click(object? sender, EventArgs e)
    {
        try
        {
            File.WriteAllText(_node.FullPath, _editor.Text, _encoding);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"저장에 실패했습니다: {ex.Message}", "간편 수정", MessageBoxButtons.OK, MessageBoxIcon.Error);
            DialogResult = DialogResult.None;
        }
    }

    private static Encoding DetectEncoding(string fullPath)
    {
        using var reader = new StreamReader(fullPath, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
        reader.Peek();
        return reader.CurrentEncoding;
    }
}
