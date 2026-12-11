using PuzzleBox.Gui.Play;

namespace PuzzleBox.Gui.Board;

/// <summary>
/// 격자 타일 판 퍼즐 화면 공용 (회전 · 슬라이딩 …): TileBoardView + 보기(제자리 표시 · 반투명 가이드 · 원본 보기).
/// 공통 진행(시간 · 실행 취소 · 완성 · 저장)은 PlayPageBase.
/// </summary>
public abstract class BoardPageBase : PlayPageBase
{
    protected readonly TileBoardView Board;

    protected BoardPageBase(string emptyText) : this(emptyText, new TileBoardView()) { }

    BoardPageBase(string emptyText, TileBoardView board) : base(emptyText, board) => Board = board;

    protected override IEnumerable<ToolStripItem> ViewMenuItems()
    {
        ToolStripMenuItem Toggle(string text, Keys key, Action<bool> set)
        {
            var mi = new ToolStripMenuItem(text, null, null, key);
            mi.Click += (_, _) => { mi.Checked = !mi.Checked; set(mi.Checked); };
            return mi;
        }
        yield return Toggle("제자리 표시(&C)", Keys.F2, v => Board.ShowCorrect = v);
        yield return Toggle("반투명 가이드(&G)", Keys.F3, v => Board.ShowGuide = v);
        yield return Toggle("원본 보기(&V)", Keys.F4, v => Board.ShowOriginal = v);
    }

    protected override void OnImagesReady(Bitmap display, Bitmap? answer) => Board.SetImages(display, answer);
    protected override void OnCompletedChanged(bool completed) => Board.Completed = completed;
}
