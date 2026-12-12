using System.Text.Json.Nodes;
using PuzzleBox.Core.Model;
using PuzzleBox.Gui.Play;

namespace PuzzleBox.Minesweeper.Gui;

/// <summary>
/// 지뢰찾기 화면 (기획서 3.8): 덮개(실루엣/원본)에서 칸을 열 때마다 그 자리 답안이 보임.
/// 클릭: 열기 (연 숫자: 둘레 열기), 오른쪽 클릭: 깃발, 휠: 확대, 끌기: 이동. 지뢰를 밟으면 목숨 1 차감
/// </summary>
public sealed class MinesweeperPage : PlayPageBase
{
    protected override string ModeId => MinesweeperMode.ModeId;
    readonly ZoomPanView _view;
    readonly System.Windows.Forms.Timer _fx = new() { Interval = 30 };
    MinesweeperOptions _options = new();
    MinesweeperGame? _game;
    MinesRenderer? _renderer;
    Bitmap? _answer;
    Size _imageSize;
    int _version;
    float _done;
    DateTime _flashUntil;

    public MinesweeperPage() : this(new ZoomPanView { Dock = DockStyle.Fill }) { }

    MinesweeperPage(ZoomPanView view) : base("지뢰찾기\n클릭: 열기 · 오른쪽 클릭: 깃발 · 연 숫자 클릭: 둘레 열기\n휠: 확대 · 끌기: 이동", view)
    {
        Text = "지뢰찾기";
        _view = view;
        _view.ImageClicked += p => Act(c => _game!.Open(c) != MinesweeperGame.Result.None, p);
        _view.ImageRightClicked += p => Act(c => _game!.ToggleFlag(c), p);
        _view.PaintOverlay += PaintBoard;
        _fx.Tick += (_, _) =>
        {
            if (IsCompleted) _done = Math.Min(1, _done + 0.04f);
            if ((!IsCompleted || _done >= 1) && DateTime.Now > _flashUntil) _fx.Stop();
            _view.Invalidate();
        };
    }

    protected override IEnumerable<ToolStripItem> GameMenuItems()
    {
        yield return new ToolStripMenuItem("전체 보기(&F)", null, (_, _) => _view.ResetView(), Keys.Control | Keys.D0);
    }

    // 실패하면 처음부터 · 새로 섞기로 다시
    protected override Bitmap CreateDisplay(PuzzleDocument puzzle, Bitmap original, Bitmap? answer)
    {
        _options = MinesweeperOptions.FromJson(Options(puzzle));
        _imageSize = original.Size;
        return base.CreateDisplay(puzzle, original, answer);
    }

    protected override void OnImagesReady(Bitmap display, Bitmap? answer)
    {
        _answer = answer ?? display;
        _view.Image = display;
    }

    protected override void StartNew(PuzzleDocument puzzle, ulong seed) => Use(new MinesweeperGame(_options, seed));

    protected override bool Restore(PuzzleDocument puzzle, JsonObject state)
    {
        var g = MinesweeperGame.FromJson(state, _options);
        if (g == null) return false;
        Use(g);
        return true;
    }

    void Use(MinesweeperGame game)
    {
        _game = game;
        _renderer?.Dispose();
        _renderer = new MinesRenderer(_options.Columns, _options.Rows, _imageSize.Width, _imageSize.Height);
        _done = 0;
        _version++;
        _view.Invalidate();
    }

    void Act(Func<int, bool> action, PointF p)
    {
        if (_game == null || _renderer == null || IsCompleted || _game.IsLost) return;
        int lives = _game.LivesLeft;
        if (!action(_renderer.CellAt(p))) return;
        if (_game.LivesLeft < lives) { _flashUntil = DateTime.Now.AddMilliseconds(500); _fx.Start(); }
        _version++;
        AfterMove();
    }

    void PaintBoard(Graphics g)
    {
        if (_game == null || _renderer == null || _answer == null) return;
        var state = g.Save();
        using (var m = _view.ImageTransform) g.Transform = m;
        _renderer.Paint(g, _view.ClientSize, _game, _version, _answer, _done, _game.IsLost);
        g.Restore(state);
        if (DateTime.Now < _flashUntil)
            using (var red = new SolidBrush(Color.FromArgb(70, 231, 76, 60))) g.FillRectangle(red, _view.ClientRectangle);
        string? banner = IsCompleted && _done >= 1 ? "완성!" : _game.IsLost ? "목숨을 모두 잃었습니다 · 게임 › 처음부터 (Ctrl+R)" : null;
        if (banner != null)
            TextRenderer.DrawText(g, banner, Theme.TitleFont, new Rectangle(0, 12, _view.Width, 40),
                IsCompleted ? Color.FromArgb(46, 204, 113) : Color.FromArgb(231, 76, 60), TextFormatFlags.HorizontalCenter);
    }

    protected override void OnCompletedChanged(bool completed)
    {
        if (completed) _fx.Start();
        else _done = 0;
        _view.Invalidate();
    }

    protected override JsonObject SaveState() => _game?.ToJson() ?? new JsonObject();
    protected override int Moves => _game?.Moves ?? 0;
    protected override bool Solved => _game?.IsSolved ?? false;
    protected override bool CanUndo => false;
    protected override bool UndoMove() => false;
    protected override string ProgressText => _game == null ? "" :
        $"목숨 {new string('♥', Math.Max(0, _game.LivesLeft))}{new string('♡', Math.Max(0, _options.Lives - _game.LivesLeft))}   ·   " +
        $"지뢰 {_game.MineCount - _game.Flags}   ·   남은 칸 {_game.SafeLeft}" + (_game.Field is { Solvable: false } && _options.NoGuess ? "   ·   (추측이 필요할 수 있음)" : "");

    protected override void Dispose(bool disposing)
    {
        if (disposing) { _fx.Dispose(); _renderer?.Dispose(); }
        base.Dispose(disposing);
    }
}
