using System.Text.Json.Nodes;
using PuzzleBox.Core.Model;
using PuzzleBox.Gui.Board;
using PuzzleBox.Gui.Imaging;

namespace PuzzleBox.Rotation.Gui;

/// <summary>
/// 회전 퍼즐 화면: 탭(왼쪽 클릭) → 시계 방향 회전, 오른쪽 클릭 → 반시계, 끌어 놓기 → 두 타일 교환.
/// 타일이 위치 · 방향 모두 맞으면 그 자리에 답안 이미지 공개 (기획서 4.1).
/// </summary>
public sealed class RotationPage : BoardPageBase
{
    protected override string ModeId => RotationMode.ModeId;
    RotationBoard? _b;

    public RotationPage() : base("회전 퍼즐\n탭: 회전 · 끌어 놓기: 교환")
    {
        Text = "회전 퍼즐";
        Board.CellClicked += (pos, button) =>
        {
            if (_b == null || IsCompleted) return;
            if (_b.Rotate(pos, clockwise: button != MouseButtons.Right)) AfterMove();
        };
        Board.CellDragged += (a, b) => { if (_b != null && !IsCompleted && _b.Swap(a, b)) AfterMove(); };
        Board.TileAt = p => _b == null ? (p, 0) : (_b.TileAt(p), _b.TurnAt(p));
        Board.IsCorrect = p => _b?.IsCorrect(p) ?? false;
        Board.RevealAnswer = p => _b?.IsCorrect(p) ?? false;
    }

    (RotationOptions Options, int Step) Settings(PuzzleDocument puzzle)
    {
        var o = RotationOptions.FromJson(Options(puzzle));
        return (o, RotationBoard.StepFor(o.Grid, puzzle.ImageWidth, puzzle.ImageHeight));
    }

    protected override void StartNew(PuzzleDocument puzzle, ulong seed)
    {
        var (o, step) = Settings(puzzle);
        Bind(RotationBoard.Shuffled(o.Grid, step, seed));
    }

    protected override bool Restore(PuzzleDocument puzzle, JsonObject state)
    {
        var (o, step) = Settings(puzzle);
        var b = RotationBoard.FromJson(state, o.Grid, step);
        if (b == null) return false;
        Bind(b);
        return true;
    }

    void Bind(RotationBoard b)
    {
        _b = b;
        Board.Grid = b.Grid;
        if (DisplayImage != null)
        {
            var (classes, sym) = TileSimilarity.Analyze(DisplayImage, b.Grid);
            if (b.Step == 2) for (int i = 0; i < sym.Length; i++) sym[i] &= 0b0100;   // 직사각형 타일은 180°만
            b.SetEquivalence(classes, sym);
        }
    }

    protected override JsonObject SaveState() => _b?.ToJson() ?? new JsonObject();
    protected override int Moves => _b?.Moves ?? 0;
    protected override bool Solved => _b?.IsSolved ?? false;
    protected override bool CanUndo => _b?.CanUndo ?? false;
    protected override bool UndoMove() => _b?.Undo() ?? false;
    protected override string ProgressText => _b == null ? "" : $"맞은 타일 {_b.CorrectCount}/{_b.Grid.Count}";
}
