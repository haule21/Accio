using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using Accio.Services.Core;

namespace Accio.Forms;

/// <summary>
/// 쿼리 루트를 직접 입력받는 대화상자.
/// 드라이브/네트워크(UNC) 경로 또는 Git 저장소 주소(GitHub/GitLab)를 받는다.
/// Git 주소는 clone 없이 API로 폴더 구조를 바로 읽어온다.
/// </summary>
public sealed class SourceInputForm : Form
{
    private readonly TextBox _input;

    public string Source => _input.Text.Trim().Trim('"');

    public SourceInputForm(string? initial)
    {
        Text = "경로 또는 Git 주소로 연결";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(500, 160);

        var label = new Label
        {
            Text = "드라이브/네트워크 경로 또는 Git 저장소 주소를 입력하세요.\n" +
                   "예) D:\\Queries   \\\\server\\share\\queries\n" +
                   "     https://github.com/haule21/Accio/tree/main/Samples/QueryRoot",
            Location = new Point(12, 10),
            Size = new Size(476, 52),
        };

        _input = new TextBox
        {
            Location = new Point(12, 66),
            Width = 476,
            Text = initial ?? string.Empty,
        };

        var hint = new Label
        {
            Text = "Git 주소는 내려받지(clone) 않고 폴더 구조를 바로 읽어옵니다. (GitHub / GitLab, 읽기 전용)",
            Location = new Point(12, 94),
            Size = new Size(476, 18),
            ForeColor = SystemColors.GrayText,
        };

        var ok = new Button { Text = "연결", DialogResult = DialogResult.OK, Location = new Point(332, 122), Width = 75 };
        var cancel = new Button { Text = "취소", DialogResult = DialogResult.Cancel, Location = new Point(413, 122), Width = 75 };

        ok.Click += (_, _) =>
        {
            var value = Source;
            bool valid = RepositorySource.IsRemote(value)
                ? RepositorySource.TryParse(value) is not null
                : value.Length > 0 && Directory.Exists(value);
            if (!valid)
            {
                MessageBox.Show(this,
                    RepositorySource.IsRemote(value)
                        ? "Git 저장소 주소 형식이 올바르지 않습니다.\n예) https://github.com/owner/repo"
                        : "폴더를 찾을 수 없습니다. 경로를 확인해 주세요.",
                    Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                DialogResult = DialogResult.None;
            }
        };

        AcceptButton = ok;
        CancelButton = cancel;
        Controls.AddRange(new Control[] { label, _input, hint, ok, cancel });
    }
}
