using System;
using System.Diagnostics;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;
using Accio.Services.Core.Auth;

namespace Accio.Forms;

/// <summary>
/// 🔑 계정 연결: Google Drive / Microsoft(OneDrive·SharePoint·Teams) 로그인과 OAuth 앱 등록 정보 설정.
/// </summary>
public sealed class AccountsForm : Form
{
    private const string SetupDocUrl = "https://github.com/haule21/Accio/blob/main/docs/CLOUD_AUTH_SETUP.md";

    private readonly TextBox _googleClientId = new() { Width = 330 };
    private readonly TextBox _googleSecret = new() { Width = 330, UseSystemPasswordChar = true };
    private readonly Label _googleStatus = new() { AutoSize = true };
    private readonly Button _googleLogin = new() { Text = "로그인", Width = 80 };
    private readonly Button _googleLogout = new() { Text = "로그아웃", Width = 80 };

    private readonly TextBox _msClientId = new() { Width = 330 };
    private readonly TextBox _msTenant = new() { Width = 330, PlaceholderText = "common (회사·개인 계정 모두)" };
    private readonly Label _msStatus = new() { AutoSize = true };
    private readonly Button _msLogin = new() { Text = "로그인", Width = 80 };
    private readonly Button _msLogout = new() { Text = "로그아웃", Width = 80 };

    public AccountsForm()
    {
        Text = "🔑 계정 연결 (클라우드 드라이브)";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(500, 420);

        var settings = AuthSettings.Load();
        _googleClientId.Text = settings.GoogleClientId ?? string.Empty;
        _googleSecret.Text = settings.GoogleClientSecret ?? string.Empty;
        _msClientId.Text = settings.MicrosoftClientId ?? string.Empty;
        _msTenant.Text = settings.MicrosoftTenant ?? string.Empty;

        var intro = new Label
        {
            Text = "인증이 필요한 Google Drive / OneDrive·SharePoint·Teams 폴더 링크를 읽으려면 로그인하세요.\n" +
                   "로그인은 기본 브라우저에서 진행되며, 토큰은 이 PC의 Windows 계정으로 암호화해 저장합니다.",
            Location = new Point(12, 10),
            Size = new Size(476, 36),
        };

        var google = BuildGroup("Google Drive", 52,
            ("Client ID", _googleClientId), ("Client Secret", _googleSecret),
            _googleStatus, _googleLogin, _googleLogout);

        var ms = BuildGroup("Microsoft (OneDrive · SharePoint · Teams)", 196,
            ("앱(Client) ID", _msClientId), ("테넌트", _msTenant),
            _msStatus, _msLogin, _msLogout);

        var help = new LinkLabel
        {
            Text = "Client ID 발급 방법 (처음 한 번, 관리자/개발자용)",
            Location = new Point(12, 348),
            AutoSize = true,
        };
        help.LinkClicked += (_, _) => Process.Start(new ProcessStartInfo(SetupDocUrl) { UseShellExecute = true });

        var close = new Button { Text = "저장 후 닫기", DialogResult = DialogResult.OK, Location = new Point(388, 380), Width = 100 };
        close.Click += (_, _) => SaveSettings();

        _googleLogin.Click += async (_, _) => await LoginAsync(CloudAuth.GoogleKey);
        _msLogin.Click += async (_, _) => await LoginAsync(CloudAuth.MicrosoftKey);
        _googleLogout.Click += (_, _) => { CloudAuth.SignOut(CloudAuth.GoogleKey); RefreshStatus(); };
        _msLogout.Click += (_, _) => { CloudAuth.SignOut(CloudAuth.MicrosoftKey); RefreshStatus(); };

        AcceptButton = close;
        Controls.AddRange(new Control[] { intro, google, ms, help, close });
        RefreshStatus();
    }

    private static GroupBox BuildGroup(string title, int top, (string Label, TextBox Box) row1, (string Label, TextBox Box) row2,
        Label status, Button login, Button logout)
    {
        var group = new GroupBox { Text = title, Location = new Point(12, top), Size = new Size(476, 136) };

        group.Controls.Add(new Label { Text = row1.Label, Location = new Point(10, 26), Size = new Size(110, 20) });
        row1.Box.Location = new Point(126, 23);
        group.Controls.Add(row1.Box);

        group.Controls.Add(new Label { Text = row2.Label, Location = new Point(10, 56), Size = new Size(110, 20) });
        row2.Box.Location = new Point(126, 53);
        group.Controls.Add(row2.Box);

        status.Location = new Point(10, 98);
        login.Location = new Point(290, 92);
        logout.Location = new Point(376, 92);
        group.Controls.AddRange(new Control[] { status, login, logout });
        return group;
    }

    private void SaveSettings()
    {
        var settings = AuthSettings.Load();
        settings.GoogleClientId = Blank(_googleClientId.Text);
        settings.GoogleClientSecret = Blank(_googleSecret.Text);
        settings.MicrosoftClientId = Blank(_msClientId.Text);
        settings.MicrosoftTenant = Blank(_msTenant.Text);
        settings.Save();
    }

    private async Task LoginAsync(string key)
    {
        SaveSettings();
        var (status, login) = key == CloudAuth.GoogleKey ? (_googleStatus, _googleLogin) : (_msStatus, _msLogin);
        login.Enabled = false;
        status.ForeColor = SystemColors.ControlText;
        status.Text = "⏳ 브라우저에서 로그인을 완료해 주세요...";
        try
        {
            await Task.Run(() => CloudAuth.SignIn(key));
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "로그인 실패", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        finally
        {
            login.Enabled = true;
            RefreshStatus();
            Activate();
        }
    }

    private void RefreshStatus()
    {
        SetStatus(_googleStatus, _googleLogout, CloudAuth.GoogleKey);
        SetStatus(_msStatus, _msLogout, CloudAuth.MicrosoftKey);
    }

    private static void SetStatus(Label label, Button logout, string key)
    {
        var signedIn = CloudAuth.IsSignedIn(key);
        label.Text = signedIn ? "✅ 로그인됨: " + (CloudAuth.GetAccount(key) ?? "(계정)") : "로그인 안 됨";
        label.ForeColor = signedIn ? Color.ForestGreen : SystemColors.GrayText;
        logout.Enabled = signedIn;
    }

    private static string? Blank(string s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
}
