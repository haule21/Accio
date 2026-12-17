using System;
using System.Drawing;
using System.Windows.Forms;
using Accio.Services.OsGit;

namespace Accio.Forms;

/// <summary>
/// Git 저장소 주소를 입력받는 작은 대화상자.
/// clone된 폴더가 없어도 주소만으로 쿼리 루트를 연결할 수 있게 한다.
/// </summary>
public sealed class RepositoryUrlForm : Form
{
    private readonly TextBox _urlBox;

    public string RepositoryUrl => _urlBox.Text.Trim();

    public RepositoryUrlForm(string? initialUrl)
    {
        Text = "Git 저장소 주소로 연결";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(480, 150);

        var label = new Label
        {
            Text = "저장소 주소 (브랜치/하위 폴더 주소도 가능):\n" +
                   "예) https://github.com/haule21/Accio/tree/main/Samples/QueryRoot",
            Location = new Point(12, 12),
            Size = new Size(456, 36),
        };

        _urlBox = new TextBox
        {
            Location = new Point(12, 54),
            Width = 456,
            Text = initialUrl ?? string.Empty,
        };

        var hint = new Label
        {
            Text = "받은 저장소 위치: " + QueryActionService.RepositoriesDirectory,
            Location = new Point(12, 82),
            Size = new Size(456, 18),
            ForeColor = SystemColors.GrayText,
            AutoEllipsis = true,
        };

        var ok = new Button { Text = "연결", DialogResult = DialogResult.OK, Location = new Point(312, 112), Width = 75 };
        var cancel = new Button { Text = "취소", DialogResult = DialogResult.Cancel, Location = new Point(393, 112), Width = 75 };

        ok.Click += (_, e) =>
        {
            if (RepositorySource.TryParse(RepositoryUrl) is null)
            {
                MessageBox.Show(this, "저장소 주소 형식이 올바르지 않습니다.\n예) https://github.com/owner/repo", Text,
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                DialogResult = DialogResult.None;
            }
        };

        AcceptButton = ok;
        CancelButton = cancel;
        Controls.AddRange(new Control[] { label, _urlBox, hint, ok, cancel });
    }
}
