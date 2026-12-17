using System;
using System.Drawing;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using Accio.Services.Core;

namespace Accio.Forms;

/// <summary>
/// 🔗 주소로 연결: 폴더 경로나 주소를 붙여넣는 대화상자.
/// (드라이브/네트워크 경로, Git 저장소 주소, Teams·SharePoint·OneDrive·Google Drive 폴더 주소)
/// </summary>
public sealed class SourceInputForm : Form
{
    private readonly TextBox _input;

    public string Source => _input.Text.Trim().Trim('"');

    public SourceInputForm(string? initial)
    {
        Text = "주소로 연결";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(460, 236);
        Font = new Font("Segoe UI", 9f);

        var title = new Label
        {
            Text = "폴더 경로나 주소를 붙여넣으세요",
            Font = new Font(Font, FontStyle.Bold),
            Location = new Point(14, 14),
            AutoSize = true,
        };

        _input = new TextBox
        {
            Location = new Point(14, 40),
            Width = 432,
            Text = initial ?? string.Empty,
        };

        var examples = new Label
        {
            Text = "•  내 PC · 공유 폴더     D:\\쿼리,  \\\\서버\\공유폴더\n" +
                   "•  Git 저장소               https://github.com/이름/저장소\n" +
                   "•  Teams · OneDrive · Google Drive 폴더 주소",
            Location = new Point(14, 70),
            Size = new Size(432, 52),
            ForeColor = SystemColors.GrayText,
        };

        var syncedLabel = new Label
        {
            Text = "이 PC의 클라우드 폴더",
            Location = new Point(14, 130),
            AutoSize = true,
        };

        var synced = new ComboBox
        {
            Location = new Point(14, 150),
            Width = 432,
            DropDownStyle = ComboBoxStyle.DropDownList,
        };

        // 동기화 폴더 찾기는 백그라운드에서 한다 (창이 멈추지 않도록).
        synced.Items.Add("찾는 중...");
        synced.SelectedIndex = 0;
        synced.Enabled = false;
        Shown += async (_, _) =>
        {
            List<SyncedFolder> folders;
            try
            {
                folders = await Task.Run(CloudLinks.DetectSyncedFolders);
            }
            catch (Exception)
            {
                folders = new List<SyncedFolder>();
            }

            if (IsDisposed)
            {
                return;
            }

            synced.Items.Clear();
            if (folders.Count == 0)
            {
                synced.Items.Add("(없음 — OneDrive나 PC용 Google Drive로 동기화한 폴더가 여기 나와요)");
            }
            else
            {
                synced.Items.Add("선택하세요");
                synced.Items.AddRange(folders.Select(f => (object)$"{f.DisplayName}   {f.LocalPath}").ToArray());
                synced.SelectedIndexChanged += (_, _) =>
                {
                    if (synced.SelectedIndex > 0)
                    {
                        _input.Text = folders[synced.SelectedIndex - 1].LocalPath;
                    }
                };
                synced.Enabled = true;
            }
            synced.SelectedIndex = 0;
        };

        var ok = new Button { Text = "연결", DialogResult = DialogResult.OK, Location = new Point(290, 196), Width = 75 };
        var cancel = new Button { Text = "취소", DialogResult = DialogResult.Cancel, Location = new Point(371, 196), Width = 75 };

        ok.Click += (_, _) =>
        {
            var value = Source;
            var valid = IsValid(value);
            if (valid != true)
            {
                MessageBox.Show(this,
                    valid is null
                        ? "이 경로가 응답하지 않아요. 네트워크 드라이브 연결을 확인해 주세요."
                        : "열 수 없는 주소예요. 경로나 주소를 다시 확인해 주세요.",
                    Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                DialogResult = DialogResult.None;
            }
        };

        AcceptButton = ok;
        CancelButton = cancel;
        Controls.AddRange(new Control[] { title, _input, examples, syncedLabel, synced, ok, cancel });
    }

    /// <summary>true = 열 수 있음, false = 잘못된 주소, null = 경로가 응답 없음.</summary>
    private static bool? IsValid(string value)
    {
        if (value.Length == 0)
        {
            return false;
        }

        if (CloudLinks.GetKind(value) != CloudLinkKind.None)
        {
            return true; // 연결 단계에서 PC의 동기화 폴더를 찾는다
        }

        return RemoteSources.IsRemote(value)
            ? RemoteSources.FindProvider(value) is not null
            : PathProbe.DirectoryExists(value);
    }
}
