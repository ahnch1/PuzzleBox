using System.Text.Json.Nodes;
using PuzzleBox.Core.Model;
using PuzzleBox.Gui.Play;

namespace PuzzleBox.Jigsaw.Gui;

/// <summary>
/// 직소 화면 (기획서 3.3): 조각을 끌어 맞춤, 가까이 놓으면 붙고 묶음째 이동, 판 제자리 근처면 고정되며 답안 공개.
/// 맨 위 설정 줄: 조각 수 → '새 퍼즐'로 반영. 격자는 그림 비율로, 조각 모양 · 배치는 시드로 플레이할 때 만듦
/// </summary>
public sealed class JigsawPage : PlayPageBase
{
    protected override string ModeId => JigsawMode.ModeId;
    const float RenderScale = 0.5f;   // 조각 그림 배율 (2520 → 1260): 화면 크기 정도, 2배 확대까지 충분

    readonly JigsawView _view;
    readonly ComboBox _pieceChoice;
    JigsawGame? _game;
    JigsawPieces? _pieces;

    public JigsawPage() : this(new JigsawView { Dock = DockStyle.Fill }) { }

    JigsawPage(JigsawView view) : base("직소 퍼즐\n조각 끌기: 이동 · 가까이 놓으면 붙음 · 제자리 근처면 고정\n빈 곳 끌기: 화면 이동 · 휠: 확대", view)
    {
        Text = "직소 퍼즐";
        _view = view;
        _view.PieceDropped += AfterMove;
        var bar = new PlaySettingsBar();
        // 값 = 단계 번호 (0, 1, 2)
        _pieceChoice = bar.AddChoice("조각 수", 0, JigsawOptions.PieceSteps.Length - 1, 0, i => $"{JigsawOptions.PieceSteps[i]}조각");
        bar.AddButton("새 퍼즐 (섞기)", NewShuffle);
        Controls.Add(bar);
    }

    protected override IEnumerable<ToolStripItem> GameMenuItems()
    {
        yield return new ToolStripMenuItem("전체 보기(&F)", null, (_, _) => _view.ResetView(), Keys.Control | Keys.D0);
    }

    JigsawOptions Opts => JigsawOptions.FromJson(Settings);

    protected override JsonObject NormalizeSettings(JsonObject raw) => JigsawOptions.FromJson(raw).ToJson();

    protected override void ShowSettings(JsonObject settings) =>
        PlaySettingsBar.Select(_pieceChoice, Array.IndexOf(JigsawOptions.PieceSteps, JigsawOptions.FromJson(settings).Pieces));

    protected override JsonObject? ReadSettings(JsonObject current) =>
        (JigsawOptions.FromJson(current) with { Pieces = JigsawOptions.PieceSteps[PlaySettingsBar.Value(_pieceChoice)] }).ToJson();

    // 새 그림: 예전 그림으로 만든 조각은 버림
    protected override void OnImagesReady(Bitmap display, Bitmap? answer) { _pieces?.Dispose(); _pieces = null; _game = null; }

    Size ImageSize => OriginalImage!.Size;

    protected override void StartNew(PuzzleDocument puzzle, ulong seed) =>
        Use(JigsawGame.New(Opts.GridFor(ImageSize.Width, ImageSize.Height), ImageSize.Width, ImageSize.Height, seed));

    protected override bool Restore(PuzzleDocument puzzle, JsonObject state)
    {
        var g = JigsawGame.FromJson(state, Opts.GridFor(ImageSize.Width, ImageSize.Height), ImageSize.Width, ImageSize.Height);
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
            try { _pieces = new JigsawPieces(game.Cut, OriginalImage!, AnswerImage, RenderScale); }
            finally { Cursor = Cursors.Default; }
        }
        _view.Completed = false;
        _view.SetGame(game, _pieces!, DisplayImage!, AnswerImage ?? OriginalImage!);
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
        if (disposing) _pieces?.Dispose();
        base.Dispose(disposing);
    }
}
