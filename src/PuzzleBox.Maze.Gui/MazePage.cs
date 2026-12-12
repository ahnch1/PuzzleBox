using System.Text.Json.Nodes;
using PuzzleBox.Core.Model;
using PuzzleBox.Gui.Play;

namespace PuzzleBox.Maze.Gui;

/// <summary>
/// 미로찾기 화면 (기획서 3.10): 출발점(초록)부터 끌어서 길을 그림, 되돌아가면 지워짐, 도착점(빨강)에 닿으면 답안 공개.
/// 빈 곳 끌기: 이동, 휠: 확대 (큰 미로), 방향키: 한 칸씩. 옵션: 지나간 길 주변 답안 공개
/// </summary>
public sealed class MazePage : PlayPageBase
{
    protected override string ModeId => MazeMode.ModeId;
    static readonly Color Accent = Color.FromArgb(241, 196, 15);

    readonly ZoomPanView _view;
    readonly System.Windows.Forms.Timer _fade = new() { Interval = 30 };
    MazeOptions _options = new();
    MazeGame? _game;
    MazeRenderer? _renderer;
    Bitmap? _answer;
    Size _imageSize;
    int _pathVersion;
    float _done;

    public MazePage() : this(new ZoomPanView { Dock = DockStyle.Fill, MaxZoom = 12 }) { }

    MazePage(ZoomPanView view) : base("미로찾기\n초록 점에서 끌어 길을 그리세요 · 되돌아가면 지워짐 · 방향키: 한 칸\n휠: 확대 · 빈 곳 끌기: 이동", view)
    {
        Text = "미로찾기";
        _view = view;
        _view.StrokeStart = p => _game != null && !IsCompleted && _renderer != null && _game.BeginStroke(_renderer.CellAt(p));
        _view.StrokeMove += p => { if (_game != null && _renderer != null && _game.DragTo(_renderer.CellAt(p))) Changed(); };
        _view.StrokeEnd += () => { _game?.EndStroke(); AfterMove(); };
        _view.PaintOverlay += PaintMaze;
        _fade.Tick += (_, _) =>
        {
            _done = Math.Min(1, _done + 0.04f);
            if (_done >= 1) _fade.Stop();
            _view.Invalidate();
        };
    }

    protected override IEnumerable<ToolStripItem> GameMenuItems()
    {
        yield return new ToolStripMenuItem("전체 보기(&F)", null, (_, _) => _view.ResetView(), Keys.Control | Keys.D0);
        yield return new ToolStripMenuItem("현재 위치로(&P)", null, (_, _) => FocusEnd(), Keys.Control | Keys.P);
    }

    protected override Bitmap CreateDisplay(PuzzleDocument puzzle, Bitmap original, Bitmap? answer)
    {
        _options = MazeOptions.FromJson(Options(puzzle));
        _imageSize = original.Size;
        return base.CreateDisplay(puzzle, original, answer);
    }

    protected override void OnImagesReady(Bitmap display, Bitmap? answer)
    {
        _answer = answer ?? display;   // 답안이 없으면 원본이 드러남
        _view.Image = display;
    }

    protected override void StartNew(PuzzleDocument puzzle, ulong seed) => Use(new MazeGame(_options, seed));

    protected override bool Restore(PuzzleDocument puzzle, JsonObject state)
    {
        var g = MazeGame.FromJson(state, _options);
        if (g == null) return false;
        Use(g);
        return true;
    }

    void Use(MazeGame game)
    {
        _game = game;
        _renderer?.Dispose();
        _renderer = new MazeRenderer(game.Grid, _imageSize.Width, _imageSize.Height);
        _done = 0;
        Changed();
    }

    void Changed() { _pathVersion++; _view.Invalidate(); }

    void PaintMaze(Graphics g)
    {
        if (_game == null || _renderer == null) return;
        var state = g.Save();
        using (var m = _view.ImageTransform) g.Transform = m;
        _renderer.Paint(g, _view.ClientSize, _game.Path, _pathVersion, _answer, _options.RevealTrail ? _options.TrailRadius : -1, _done, Accent);
        g.Restore(state);
        if (IsCompleted && _done >= 1)
            TextRenderer.DrawText(g, "도착!", Theme.TitleFont, new Rectangle(0, 12, _view.Width, 40), Color.FromArgb(46, 204, 113), TextFormatFlags.HorizontalCenter);
    }

    void FocusEnd()
    {
        if (_game == null || _renderer == null) return;
        var c = _renderer.Center(_game.End);
        _view.CenterOn(c.X, c.Y, Math.Max(2, _game.Grid.Columns / 12.0));
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        byte dir = keyData switch { Keys.Up => MazeGrid.N, Keys.Down => MazeGrid.S, Keys.Left => MazeGrid.W, Keys.Right => MazeGrid.E, _ => 0 };
        if (dir == 0 || _game == null || IsCompleted) return base.ProcessCmdKey(ref msg, keyData);
        int next = _game.Grid.Neighbor(_game.End, dir);
        _game.BeginStroke(_game.End);
        if (next >= 0 && _game.Grid.Connected(_game.End, next) && _game.DragTo(next)) Changed();
        _game.EndStroke();
        AfterMove();
        return true;
    }

    protected override void OnCompletedChanged(bool completed)
    {
        if (completed) _fade.Start();
        else { _fade.Stop(); _done = 0; }
        _view.Invalidate();
    }

    protected override JsonObject SaveState() => _game?.ToJson() ?? new JsonObject();
    protected override int Moves => _game?.Moves ?? 0;
    protected override bool Solved => _game?.IsSolved ?? false;
    protected override bool CanUndo => _game?.CanUndo ?? false;
    protected override bool UndoMove() { bool ok = _game?.Undo() ?? false; Changed(); return ok; }
    protected override string ProgressText => _game == null ? "" :
        $"미로 {_game.Grid.Columns}×{_game.Grid.Rows}   ·   경로 {_game.Path.Count - 1}칸";

    protected override void Dispose(bool disposing)
    {
        if (disposing) { _fade.Dispose(); _renderer?.Dispose(); }
        base.Dispose(disposing);
    }
}
