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
        Text = "경로 / Git / 클라우드 드라이브 주소로 연결";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(520, 200);

        var label = new Label
        {
            Text = "드라이브/네트워크 경로, Git 저장소 주소, 또는 클라우드 드라이브 폴더 링크를 입력하세요.\n" +
                   "예) D:\\Queries   \\\\server\\share\\queries\n" +
                   "     https://github.com/haule21/Accio/tree/main/Samples/QueryRoot\n" +
                   "     https://drive.google.com/drive/folders/...   https://회사.sharepoint.com/:f:/s/팀/...",
            Location = new Point(12, 10),
            Size = new Size(496, 70),
        };

        _input = new TextBox
        {
            Location = new Point(12, 86),
            Width = 496,
            Text = initial ?? string.Empty,
        };

        var hint = new Label
        {
            Text = "원격 주소는 내려받지 않고 폴더 구조를 바로 읽어옵니다 (읽기 전용).\n" +
                   "Google Drive / OneDrive·SharePoint·Teams 링크는 처음에 브라우저 로그인이 뜹니다.",
            Location = new Point(12, 114),
            Size = new Size(496, 34),
            ForeColor = SystemColors.GrayText,
        };

        var ok = new Button { Text = "연결", DialogResult = DialogResult.OK, Location = new Point(352, 162), Width = 75 };
        var cancel = new Button { Text = "취소", DialogResult = DialogResult.Cancel, Location = new Point(433, 162), Width = 75 };

        ok.Click += (_, _) =>
        {
            var value = Source;
            bool remote = RemoteSources.IsRemote(value);
            bool valid = remote
                ? RemoteSources.FindProvider(value) is not null
                : value.Length > 0 && Directory.Exists(value);
            if (!valid)
            {
                MessageBox.Show(this,
                    remote
                        ? "지원하지 않는 주소 형식입니다.\n예) https://github.com/owner/repo, Google Drive / SharePoint 폴더 링크"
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
