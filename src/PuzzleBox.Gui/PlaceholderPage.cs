using PuzzleBox.Core.Model;
using PuzzleBox.Core.Modes;

namespace PuzzleBox.Gui;

/// <summary>아직 구현하지 않은 퍼즐 종류의 임시 화면: 이름 · 설명 · 개발 단계만 표시</summary>
public class PlaceholderPage : UserControl, IPuzzlePage
{
    protected IPuzzleMode Mode { get; }

    public PlaceholderPage(IPuzzleMode mode, Color accent)
    {
        Mode = mode;
        Dock = DockStyle.Fill;
        BackColor = Theme.Surface;
        Text = mode.DisplayName;
        Controls.Add(new Label
        {
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleCenter,
            Font = Theme.TitleFont,
            ForeColor = accent,
            Text = $"{mode.DisplayName}\n\n{mode.Description}\n\n{mode.Stage}단계 개발 예정",
        });
    }

    public Control View => this;
    public virtual ToolStripItem[] Menus => Array.Empty<ToolStripItem>();
    public virtual void Activate() { }
    public virtual PuzzleDocument? Current => null;
    public event Action<PuzzleDocument>? SaveRequested { add { } remove { } }
    public event Action<PuzzleDocument>? PlayRequested { add { } remove { } }
    public virtual void OpenPuzzle(PuzzleDocument puzzle, ProgressDocument? progress) =>
        MessageBox.Show($"{Mode.DisplayName}은(는) 아직 구현하지 않았습니다.", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
    public virtual ProgressDocument? CaptureProgress() => null;
    public virtual bool ConfirmClose() => true;
    public virtual void Shutdown() { }
}
