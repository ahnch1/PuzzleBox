using System.Text.Json.Nodes;
using PuzzleBox.Core.Model;
using PuzzleBox.Gui.Board;

namespace PuzzleBox.Sliding.Gui;

/// <summary>
/// 슬라이딩 퍼즐 화면: 빈칸과 같은 줄의 타일을 탭하면 그쪽으로 밀림, 방향키로 빈칸 옆 타일 이동.
/// 완성하면 전체 답안 공개 (기획서 4.1).
/// </summary>
public sealed class SlidingPage : BoardPageBase
{
    protected override string ModeId => SlidingMode.ModeId;
    SlidingBoard? _b;

    public SlidingPage() : base("슬라이딩 퍼즐\n탭: 빈칸 쪽으로 밀기 · 방향키")
    {
        Text = "슬라이딩 퍼즐";
        Board.AllowDrag = false;
        Board.CellClicked += (pos, _) => { if (_b != null && !IsCompleted && _b.Move(pos)) AfterMove(); };
        Board.TileAt = p => (_b?.TileAt(p) ?? p, 0);
        Board.IsCorrect = p => _b?.IsCorrect(p) ?? false;
        Board.IsHidden = p => _b != null && _b.IsBlank(p);
    }

    SlidingOptions Settings(PuzzleDocument puzzle) => SlidingOptions.FromJson(Options(puzzle));

    protected override void StartNew(PuzzleDocument puzzle, ulong seed) => Bind(SlidingBoard.Shuffled(Settings(puzzle).Grid, seed));

    protected override bool Restore(PuzzleDocument puzzle, JsonObject state)
    {
        var b = SlidingBoard.FromJson(state, Settings(puzzle).Grid);
        if (b == null) return false;
        Bind(b);
        return true;
    }

    void Bind(SlidingBoard b) { _b = b; Board.Grid = b.Grid; }

    /// <summary>방향키: 누른 방향으로 타일이 움직임 (← 는 빈칸 오른쪽 타일이 왼쪽으로)</summary>
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (_b != null && !IsCompleted && Visible)
        {
            var (c, r) = _b.Grid.CellOf(_b.Blank);
            (int dc, int dr)? d = keyData switch
            {
                Keys.Left => (1, 0), Keys.Right => (-1, 0), Keys.Up => (0, 1), Keys.Down => (0, -1), _ => null,
            };
            if (d is var (x, y))
            {
                int nc = c + x, nr = r + y;
                if (nc >= 0 && nc < _b.Grid.Columns && nr >= 0 && nr < _b.Grid.Rows && _b.Move(_b.Grid.IndexOf(nc, nr))) AfterMove();
                return true;
            }
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    protected override JsonObject SaveState() => _b?.ToJson() ?? new JsonObject();
    protected override int Moves => _b?.Moves ?? 0;
    protected override bool Solved => _b?.IsSolved ?? false;
    protected override bool CanUndo => _b?.CanUndo ?? false;
    protected override bool UndoMove() => _b?.Undo() ?? false;
    protected override string ProgressText => _b == null ? "" : $"제자리 {_b.CorrectCount}/{_b.Grid.Count - 1}";
}
