using System.Text;

namespace PuzzleBox.Windows.Shell;

/// <summary>도움말 › PuzzleBox 정보: 버전, 빌드 날짜, 게임 설명 (스크롤되는 글 상자)</summary>
public sealed class AboutForm : Form
{
    public AboutForm(IReadOnlyList<IPuzzleModule> modules)
    {
        AppBranding.Apply(this, "정보");
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(520, 460);
        Font = Theme.UiFont;
        BackColor = Color.White;

        var icon = new PictureBox
        {
            Size = new Size(64, 64), Location = new Point(20, 20), SizeMode = PictureBoxSizeMode.Zoom,
            Image = AppBranding.Icon is { } ic ? new Icon(ic, 64, 64).ToBitmap() : null,
        };
        var name = new Label { Text = "PuzzleBox", Font = Theme.TitleFont, AutoSize = true, Location = new Point(100, 22) };
        var info = new Label
        {
            Text = $"버전 {AppInfo.Version}\n빌드 날짜 {AppInfo.BuildDate}",
            AutoSize = true, Location = new Point(102, 54), ForeColor = Color.DimGray,
        };
        var text = new TextBox
        {
            Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, WordWrap = true,
            BackColor = Theme.Surface, BorderStyle = BorderStyle.FixedSingle,
            Location = new Point(20, 100), Size = new Size(480, 300),
            Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
            Text = Description(modules),
        };
        var ok = new Button
        {
            Text = "확인", DialogResult = DialogResult.OK, Size = new Size(90, 30),
            Location = new Point(410, 414), Anchor = AnchorStyles.Bottom | AnchorStyles.Right,
        };
        Controls.AddRange([icon, name, info, text, ok]);
        AcceptButton = CancelButton = ok;
        Shown += (_, _) => { text.SelectionLength = 0; ok.Focus(); };   // 글이 전부 선택된 채로 열리지 않게
    }

    /// <summary>게임 설명: 소개 · 퍼즐 종류(모듈에서) · 사용 방법</summary>
    static string Description(IReadOnlyList<IPuzzleModule> modules)
    {
        var sb = new StringBuilder();
        sb.AppendLine("이미지로 만드는 퍼즐 게임 모음입니다.");
        sb.AppendLine("그림 한 장(과 답안 그림)으로 퍼즐을 만들면, 같은 퍼즐 파일을 모든 퍼즐 종류로 플레이할 수 있습니다.");
        sb.AppendLine();
        sb.AppendLine("■ 퍼즐 종류");
        foreach (var m in modules) sb.AppendLine($"  · {m.Mode.DisplayName}: {m.Mode.Description}");
        sb.AppendLine();
        sb.AppendLine("■ 사용 방법");
        sb.AppendLine("  · 파일 › 이미지로 플레이 (Ctrl+I) 또는 이미지를 창에 끌어 놓기: 크기 · 맞춤 방식 · 종류 · 설정을 고르고 바로 플레이합니다.");
        sb.AppendLine("    퍼즐 파일로 저장하지 않으면 진행은 남지 않습니다 (설정 창의 '퍼즐 파일로도 저장').");
        sb.AppendLine("  · 파일 › 퍼즐 열기 (Ctrl+O) 또는 퍼즐 파일을 창에 끌어 놓기: 지금 화면의 종류로 플레이합니다.");
        sb.AppendLine("  · 파일 › 새 퍼즐 만들기 (Ctrl+N): 답안 이미지 · 실루엣까지 정해 퍼즐 파일로 저장합니다.");
        sb.AppendLine("  · 왼쪽 막대에서 종류를 바꾸면 같은 퍼즐을 그 종류로 플레이합니다.");
        sb.AppendLine("  · 화면 맨 위 설정 줄에서 크기 등을 바꾸고 '새 퍼즐'을 누르면 새 판이 만들어집니다.");
        sb.AppendLine("    퍼즐 파일의 설정과 다르면 파일에도 저장할지 묻습니다.");
        sb.AppendLine("  · 파일 › 지금 퍼즐 수정 (Ctrl+E): 에디터에서 이미지와 설정을 고칩니다.");
        sb.AppendLine("  · 게임 › 실행 취소 (Ctrl+Z), 처음부터 (Ctrl+R), 새로 섞기 (Ctrl+Shift+R)");
        sb.AppendLine();
        sb.AppendLine("■ 저장");
        sb.AppendLine("  · 퍼즐 파일 (.pzbx): 이미지와 설정값 (암호화). 실행 폴더의 puzzles 폴더");
        sb.AppendLine("  · 진행 (.pzsave): 퍼즐과 종류마다 자동 저장되어 다음에 이어 합니다. 실행 폴더의 saves 폴더");
        return sb.ToString();   // AppendLine = \r\n (TextBox 줄바꿈)
    }
}
