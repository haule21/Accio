using System.Drawing;
using System.Windows.Forms;
using Accio.Models;

namespace Accio.Forms;

public sealed class SettingsForm : Form
{
    private readonly CheckBox _separator;
    private readonly CheckBox _doubleClick;
    private readonly CheckBox _multiSelect;

    public SettingsForm(CopySettings current)
    {
        Text = "설정";
        Icon = AppIcon.Load(SystemInformation.SmallIconSize);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        Padding = new Padding(14, 12, 14, 12);

        var layout = new TableLayoutPanel
        {
            ColumnCount = 1,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Dock = DockStyle.Fill,
        };

        _separator = AddOption(layout, "여러 파일 붙여넣기 시 구분 주석", "파일마다 -- [경로] 주석을 넣어 구분해요", current.UseSeparatorComments);
        _doubleClick = AddOption(layout, "더블클릭해야 복사", "끄면 한 번 클릭으로 바로 복사해요", current.CopyOnDoubleClick);
        _multiSelect = AddOption(layout, "파일 여러 개 선택", "Ctrl·Shift + 클릭으로 여러 파일을 골라요", current.MultiSelect);

        var buttons = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.RightToLeft,
            AutoSize = true,
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 10, 0, 0),
        };
        var cancel = new Button { Text = "취소", DialogResult = DialogResult.Cancel, Width = 80 };
        var save = new Button { Text = "저장", DialogResult = DialogResult.OK, Width = 80 };
        buttons.Controls.Add(cancel);
        buttons.Controls.Add(save);
        layout.Controls.Add(buttons);

        Controls.Add(layout);
        AcceptButton = save;
        CancelButton = cancel;
    }

    public CopySettings Result => new()
    {
        UseSeparatorComments = _separator.Checked,
        CopyOnDoubleClick = _doubleClick.Checked,
        MultiSelect = _multiSelect.Checked,
    };

    private static CheckBox AddOption(TableLayoutPanel layout, string title, string hint, bool value)
    {
        var box = new CheckBox
        {
            Text = title,
            Checked = value,
            AutoSize = true,
            Font = new Font(SystemFonts.MessageBoxFont ?? SystemFonts.DefaultFont, FontStyle.Bold),
            Margin = new Padding(0, 6, 0, 0),
        };
        var note = new Label
        {
            Text = hint,
            AutoSize = true,
            ForeColor = Color.Gray,
            Margin = new Padding(18, 0, 0, 4),
        };
        layout.Controls.Add(box);
        layout.Controls.Add(note);
        return box;
    }
}
