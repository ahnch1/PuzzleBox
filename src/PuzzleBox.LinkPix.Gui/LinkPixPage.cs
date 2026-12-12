using System.Text.Json.Nodes;
using PuzzleBox.Core.Grid;
using PuzzleBox.Core.Model;
using PuzzleBox.Gui.Imaging;
using PuzzleBox.Gui.Play;

namespace PuzzleBox.LinkPix.Gui;

/// <summary>같은 값 연결 화면 (기획서 3.5): 경로를 모두 이으면 픽셀 그림 완성 → 답안 이미지로 전환</summary>
public sealed class LinkPixPage : PlayPageBase
{
    protected override string ModeId => LinkPixMode.ModeId;
    readonly LinkPixView _view;
    readonly System.Windows.Forms.Timer _fade = new() { Interval = 30 };
    LinkPixPuzzle? _puzzle;
    Color[] _palette = [];
    LinkPixGame? _game;
    Bitmap? _final;

    public LinkPixPage() : this(new LinkPixView { Dock = DockStyle.Fill }) { }

    LinkPixPage(LinkPixView view) : base("같은 값 연결\n같은 숫자 · 같은 색 두 칸을 그 숫자만큼의 칸으로 이으세요 (1은 누르기)\n이은 칸을 누르면 지움", view)
    {
        Text = "같은 값 연결";
        _view = view;
        _view.Changed += AfterMove;
        _fade.Tick += (_, _) => { _view.Done = Math.Min(1, _view.Done + 0.03f); if (_view.Done >= 1) _fade.Stop(); };
    }

    protected override bool CanReshuffle => false;

    protected override Bitmap CreateDisplay(PuzzleDocument puzzle, Bitmap original, Bitmap? answer)
    {
        var o = LinkPixOptions.FromJson(Options(puzzle));
        var grid = o.Grid(original.Width, original.Height);
        _puzzle = o.Puzzle(grid);
        if (_puzzle == null || o.Palette == null)
        {   // 예전 파일 등: 지금 만듦
            var (pal, idx) = ColorQuantizer.Reduce(Pixelate.Average(answer ?? original, grid), o.Colors);
            _palette = pal;
            _puzzle = LinkPixSolver.MakeUnique(LinkPixPuzzle.Generate(grid, idx, o.MaxLength, puzzle.Seed)).Puzzle;
        }
        else _palette = o.Palette.Select(ColorTranslator.FromHtml).ToArray();
        _final?.Dispose();
        _final = new Bitmap(answer ?? original);
        return base.CreateDisplay(puzzle, original, answer);
    }

    protected override void OnImagesReady(Bitmap display, Bitmap? answer) { }

    protected override void StartNew(PuzzleDocument puzzle, ulong seed) => Use(new LinkPixGame(_puzzle!));

    protected override bool Restore(PuzzleDocument puzzle, JsonObject state) { Use(LinkPixGame.FromJson(state, _puzzle!)); return true; }

    void Use(LinkPixGame game)
    {
        _game = game;
        _view.Locked = false;
        _view.SetGame(game, _palette, _final!);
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
    protected override string ProgressText => _game == null ? "" :
        $"{_game.Puzzle.Grid.Columns}×{_game.Puzzle.Grid.Rows}   ·   이은 숫자 {_game.LinkedClues}/{_game.Puzzle.Clues.Count}";

    protected override void Dispose(bool disposing)
    {
        if (disposing) { _fade.Dispose(); _final?.Dispose(); }
        base.Dispose(disposing);
    }
}
