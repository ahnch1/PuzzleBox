using System.Text.Json.Nodes;
using PuzzleBox.Core.Model;
using PuzzleBox.Gui.Play;

namespace PuzzleBox.Jigsaw.Gui;

/// <summary>
/// 직소 화면 (기획서 3.3): 조각을 끌어 맞춤, 가까이 놓으면 붙고 묶음째 이동, 판 제자리 근처면 고정되며 답안 공개
/// </summary>
public sealed class JigsawPage : PlayPageBase
{
    protected override string ModeId => JigsawMode.ModeId;
    const float RenderScale = 0.5f;   // 조각 그림 배율 (2520 → 1260): 화면 크기 정도, 2배 확대까지 충분

    readonly JigsawView _view;
    JigsawOptions _options = new();
    JigsawGame? _game;
    JigsawPieces? _pieces;
    Bitmap? _original, _answer, _display;
    Size _imageSize;

    public JigsawPage() : this(new JigsawView { Dock = DockStyle.Fill }) { }

    JigsawPage(JigsawView view) : base("직소 퍼즐\n조각 끌기: 이동 · 가까이 놓으면 붙음 · 제자리 근처면 고정\n빈 곳 끌기: 화면 이동 · 휠: 확대", view)
    {
        Text = "직소 퍼즐";
        _view = view;
        _view.PieceDropped += AfterMove;
    }

    protected override IEnumerable<ToolStripItem> GameMenuItems()
    {
        yield return new ToolStripMenuItem("전체 보기(&F)", null, (_, _) => _view.ResetView(), Keys.Control | Keys.D0);
    }

    protected override Bitmap CreateDisplay(PuzzleDocument puzzle, Bitmap original, Bitmap? answer)
    {
        _options = JigsawOptions.FromJson(Options(puzzle));
        _imageSize = original.Size;
        _original?.Dispose();
        _original = new Bitmap(original);   // 조각 겉면은 원본 (base가 원본을 곧 버림)
        return base.CreateDisplay(puzzle, original, answer);
    }

    protected override void OnImagesReady(Bitmap display, Bitmap? answer) { _display = display; _answer = answer; }

    protected override void StartNew(PuzzleDocument puzzle, ulong seed) =>
        Use(JigsawGame.New(_options.GridFor(_imageSize.Width, _imageSize.Height), _imageSize.Width, _imageSize.Height, seed));

    protected override bool Restore(PuzzleDocument puzzle, JsonObject state)
    {
        var g = JigsawGame.FromJson(state, _options.GridFor(_imageSize.Width, _imageSize.Height), _imageSize.Width, _imageSize.Height);
        if (g == null) return false;
        Use(g);
        return true;
    }

    void Use(JigsawGame game)
    {
        bool sameCut = _game != null && _pieces != null && _game.Seed == game.Seed && _game.Grid == game.Grid;
        _game = game;
        if (!sameCut)
        {
            _pieces?.Dispose();
            Cursor = Cursors.WaitCursor;
            try { _pieces = new JigsawPieces(game.Cut, _original!, _answer, RenderScale); }
            finally { Cursor = Cursors.Default; }
        }
        _view.Completed = false;
        _view.SetGame(game, _pieces!, _display!, _answer ?? _original!);
    }

    protected override void OnCompletedChanged(bool completed) { _view.Completed = completed; _view.Invalidate(); }

    protected override JsonObject SaveState() => _game?.ToJson() ?? new JsonObject();
    protected override int Moves => _game?.Moves ?? 0;
    protected override bool Solved => _game?.IsSolved ?? false;
    protected override bool CanUndo => _game?.CanUndo ?? false;
    protected override bool UndoMove() { bool ok = _game?.Undo() ?? false; _view.Invalidate(); return ok; }
    protected override string ProgressText => _game == null ? "" : $"{_game.Grid.Columns}×{_game.Grid.Rows} = {_game.Count}조각   ·   고정 {_game.LockedCount}/{_game.Count}";

    protected override void Dispose(bool disposing)
    {
        if (disposing) { _pieces?.Dispose(); _original?.Dispose(); }
        base.Dispose(disposing);
    }
}
