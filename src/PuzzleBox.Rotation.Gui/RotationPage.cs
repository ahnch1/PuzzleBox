using System.Text.Json.Nodes;
using PuzzleBox.Core.Model;
using PuzzleBox.Gui.Board;
using PuzzleBox.Gui.Imaging;
using PuzzleBox.Gui.Play;

namespace PuzzleBox.Rotation.Gui;

/// <summary>
/// 회전 퍼즐 화면: 탭(왼쪽 클릭) → 시계 방향 회전, 오른쪽 클릭 → 반시계, 끌어 놓기 → 두 타일 교환.
/// 타일이 위치 · 방향 모두 맞으면 그 자리에 답안 이미지 공개 (기획서 4.1).
/// 맨 위 설정 줄: 가로 × 세로 · 회전 포함 → '새 퍼즐'로 반영 (퍼즐 파일 설정과 다르면 저장할지 물어봄).
/// </summary>
public sealed class RotationPage : BoardPageBase
{
    protected override string ModeId => RotationMode.ModeId;
    RotationBoard? _b;
    readonly ComboBox _columns, _rows;
    readonly CheckBox _rotate;
    readonly ImageStyleControls _style;

    public RotationPage() : base("회전 퍼즐\n탭: 회전 · 끌어 놓기: 교환")
    {
        Text = "회전 퍼즐";
        var bar = new PlaySettingsBar();
        _columns = bar.AddChoice("가로", RotationOptions.MinSize, RotationOptions.MaxSize, 4);
        _rows = bar.AddChoice("× 세로", RotationOptions.MinSize, RotationOptions.MaxSize, 4);
        _rotate = bar.AddCheck("회전 포함", true);
        _style = new ImageStyleControls(bar.Controls);
        bar.AddButton("새 퍼즐 (섞기)", NewShuffle);
        Controls.Add(bar);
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

    RotationOptions Opts => RotationOptions.FromJson(Settings);

    protected override JsonObject NormalizeSettings(JsonObject raw)
    {
        var o = RotationOptions.FromJson(raw);
        return (o with { Columns = o.Grid.Columns, Rows = o.Grid.Rows }).ToJson();
    }

    protected override void ShowSettings(JsonObject settings)
    {
        var o = RotationOptions.FromJson(settings);
        PlaySettingsBar.Select(_columns, o.Grid.Columns);
        PlaySettingsBar.Select(_rows, o.Grid.Rows);
        _rotate.Checked = o.Rotate;
        _style.Show(o.Style, o.QuantSize, o.QuantColors);
    }

    protected override JsonObject? ReadSettings(JsonObject current) =>
        (RotationOptions.FromJson(current) with { Columns = PlaySettingsBar.Value(_columns), Rows = PlaySettingsBar.Value(_rows), Rotate = _rotate.Checked,
            Style = _style.Style, QuantSize = _style.Size, QuantColors = _style.Colors }).ToJson();

    static int StepFor(PuzzleDocument puzzle, Core.Grid.GridSize grid) => RotationBoard.StepFor(grid, puzzle.ImageWidth, puzzle.ImageHeight);

    protected override void StartNew(PuzzleDocument puzzle, ulong seed)
    {
        var o = Opts;
        Bind(RotationBoard.Shuffled(o.Grid, StepFor(puzzle, o.Grid), seed, o.Rotate));
    }

    protected override bool Restore(PuzzleDocument puzzle, JsonObject state)
    {
        var o = Opts;
        var b = RotationBoard.FromJson(state, g => StepFor(puzzle, g));
        if (b == null || b.Grid != o.Grid || b.AllowRotate != o.Rotate) return false;
        Bind(b);
        return true;
    }

    void Bind(RotationBoard b)
    {
        _b = b;
        var o = Opts;
        var image = UseBoardImage(o.Style, o.QuantSize, o.QuantColors);   // 원본 또는 양자화 그림
        Board.Grid = b.Grid;
        if (image != null)
        {
            var (classes, sym) = TileSimilarity.Analyze(image, b.Grid);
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
