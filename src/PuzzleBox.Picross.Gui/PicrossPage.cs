using System.Text.Json.Nodes;
using PuzzleBox.Core.Grid;
using PuzzleBox.Core.Model;
using PuzzleBox.Gui.Imaging;
using PuzzleBox.Gui.Play;

namespace PuzzleBox.Picross.Gui;

/// <summary>
/// 피크로스 화면 (기획서 3.4): 숫자 힌트로 칸을 칠해 픽셀 그림 완성 → 답안 이미지로 전환 (기획서 4)
/// </summary>
public sealed class PicrossPage : PlayPageBase
{
    protected override string ModeId => PicrossMode.ModeId;
    readonly PicrossView _view;
    readonly System.Windows.Forms.Timer _fade = new() { Interval = 30 };
    PicrossOptions _options = new();
    PicrossGame? _game;
    GridSize _grid;
    bool[]? _solution;
    Bitmap? _final;

    public PicrossPage() : this(new PicrossView { Dock = DockStyle.Fill }) { }

    PicrossPage(PicrossView view) : base("피크로스\n왼쪽 끌기: 칠하기 (칠한 칸에서 시작하면 지우기)\n오른쪽 끌기: X 표시", view)
    {
        Text = "피크로스";
        _view = view;
        _view.StrokeEnded += AfterMove;
        _fade.Tick += (_, _) => { _view.Done = Math.Min(1, _view.Done + 0.03f); if (_view.Done >= 1) _fade.Stop(); };
    }

    protected override bool CanReshuffle => false;

    protected override Bitmap CreateDisplay(PuzzleDocument puzzle, Bitmap original, Bitmap? answer)
    {
        _options = PicrossOptions.FromJson(Options(puzzle));
        _grid = _options.Grid(original.Width, original.Height);
        // 정답 칸이 저장돼 있지 않으면 (예전 파일) 지금 픽셀화
        _solution = _options.Solution(_grid) ?? Pixelate.Average(answer ?? original, _grid)
            .Select(c => Pixelate.Luminance(c) < _options.Threshold != _options.Invert).ToArray();
        _final?.Dispose();
        _final = new Bitmap(answer ?? original);   // 완성 후 드러날 그림
        return base.CreateDisplay(puzzle, original, answer);
    }

    protected override void OnImagesReady(Bitmap display, Bitmap? answer) { }

    protected override void StartNew(PuzzleDocument puzzle, ulong seed) => Use(new PicrossGame(_grid, _solution!), puzzle);

    protected override bool Restore(PuzzleDocument puzzle, JsonObject state)
    {
        var g = PicrossGame.FromJson(state, _grid, _solution!);
        if (g == null) return false;
        Use(g, puzzle);
        return true;
    }

    void Use(PicrossGame game, PuzzleDocument puzzle)
    {
        _game = game;
        _view.Locked = false;
        _view.SetGame(game, _final!);
    }

    protected override void OnCompletedChanged(bool completed)
    {
        _view.Locked = completed;
        if (completed) _fade.Start();
        else { _fade.Stop(); _view.Done = 0; }
    }

    protected override JsonObject SaveState() => _game?.ToJson() ?? new JsonObject();
    protected override int Moves => _game?.Moves ?? 0;
    protected override bool Solved => _game?.IsSolved ?? false;
    protected override bool CanUndo => _game?.CanUndo ?? false;
    protected override bool UndoMove() { bool ok = _game?.Undo() ?? false; _view.Invalidate(); return ok; }
    protected override string ProgressText => _game == null ? "" : $"{_grid.Columns}×{_grid.Rows}";

    protected override void Dispose(bool disposing)
    {
        if (disposing) { _fade.Dispose(); _final?.Dispose(); }
        base.Dispose(disposing);
    }
}
