namespace PuzzleBox.Coloring.Gui;

/// <summary>이름 입력 창 (새 팔레트 이름)</summary>
sealed class NameDialog : Form
{
    readonly TextBox _text = new() { Width = 260, Margin = new Padding(12, 4, 12, 8) };

    public NameDialog(string title, string prompt, string initial, int maxLength)
    {
        Text = title;
        Font = Theme.UiFont;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        _text.MaxLength = maxLength;
        _text.Text = initial;
        var ok = new Button { Text = "확인", DialogResult = DialogResult.OK, Width = 80 };
        var cancel = new Button { Text = "취소", DialogResult = DialogResult.Cancel, Width = 80 };
        var buttons = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, AutoSize = true, Dock = DockStyle.Fill, Margin = new Padding(8, 0, 8, 8) };
        buttons.Controls.AddRange([cancel, ok]);
        var flow = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, WrapContents = false, Padding = new Padding(0, 10, 0, 0) };
        flow.Controls.AddRange([new Label { Text = prompt, AutoSize = true, Margin = new Padding(12, 0, 12, 0) }, _text, buttons]);
        Controls.Add(flow);
        AcceptButton = ok;
        CancelButton = cancel;
        Shown += (_, _) => { _text.Focus(); _text.SelectAll(); };
    }

    public string Value => _text.Text;

    /// <summary>입력 받기 (취소하면 null)</summary>
    public static string? Ask(IWin32Window? owner, string title, string prompt, string initial, int maxLength)
    {
        using var dlg = new NameDialog(title, prompt, initial, maxLength);
        return dlg.ShowDialog(owner) == DialogResult.OK ? dlg.Value : null;
    }
}
