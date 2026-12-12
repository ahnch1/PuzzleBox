using System.Drawing.Imaging;
using System.Text.Json.Nodes;
using PuzzleBox.Core.Grid;
using PuzzleBox.Core.Model;
using PuzzleBox.Gui.Play;

namespace PuzzleBox.Territory.Gui;

/// <summary>
/// 땅따먹기 화면 (기획서 3.9): 방향키 또는 끌기로 한 칸씩 움직여 선을 긋고, 차지한 땅에 닿으면 닫힘.
/// 턴제는 한 칸마다 적도 한 칸(Space: 기다리기, 실행 취소 가능), 실시간은 적이 계속 움직임.
/// 차지한 땅에는 답안이 드러나고, 목표 면적을 넘기면 전체 공개.
/// 맨 위 설정 줄: 크기 · 목표 % · 선 횟수 · 실시간 · 적 수 · 장애물 수 → '새 퍼즐'로 반영.
/// 세로 칸 수는 그림 비율, 적 · 장애물 배치는 판 시드로 만든다
/// </summary>
public sealed class TerritoryPage : PlayPageBase
{
    protected override string ModeId => TerritoryMode.ModeId;
    readonly TerritoryView _view;
    readonly System.Windows.Forms.Timer _anim = new() { Interval = 30 };
    readonly System.Windows.Forms.Timer _realTime = new() { Interval = 160 };
    readonly ComboBox _size, _bounce, _patrol, _obstacles;
    readonly NumericUpDown _target, _lines;
    readonly CheckBox _realTimeCheck;
    TerritoryOptions _options = new();   // 지금 판의 설정 (StartNew · Restore에서 Settings로 정함)
    GridSize _grid;
    TerritoryGame? _game;
    Bitmap? _cover;
    Size _imageSize = new(1, 1);

    public TerritoryPage() : this(new TerritoryView { Dock = DockStyle.Fill }) { }

    TerritoryPage(TerritoryView view) : base("땅따먹기\n방향키 · 끌기로 선을 그어 땅을 가두세요 (Space: 기다리기)\n선이 적에 닿으면 실패", view)
    {
        Text = "땅따먹기";
        _view = view;
        var bar = new PlaySettingsBar();
        _size = bar.AddChoice("크기", 0, TerritoryOptions.Sizes.Length - 1, 1, i => TerritoryOptions.Sizes[i].ToString());
        _target = bar.AddNumber("목표 %", TerritoryOptions.MinTarget, TerritoryOptions.MaxTarget, 80);
        _lines = bar.AddNumber("선 횟수", 1, TerritoryOptions.MaxLinesLimit, 20);
        _realTimeCheck = bar.AddCheck("실시간", false);
        _bounce = bar.AddChoice("튕기는 적", 0, TerritoryOptions.MaxEnemies, 2);
        _patrol = bar.AddChoice("왕복 적", 0, TerritoryOptions.MaxEnemies, 1);
        _obstacles = bar.AddChoice("장애물", 0, TerritoryOptions.MaxObstacles, 0);
        foreach (var c in new[] { _bounce, _patrol, _obstacles }) c.Width = 48;
        bar.AddButton("새 퍼즐", NewShuffle);
        Controls.Add(bar);
        _view.CellPressed += MoveToward;
        _view.CellDragged += MoveToward;
        _anim.Tick += (_, _) => Animate();
        _realTime.Tick += (_, _) => RealTimeTick();
    }

    /// <summary>설정 줄에 숫자 입력 칸 (PlaySettingsBar에 없는 넓은 범위)</summary>

    protected override JsonObject NormalizeSettings(JsonObject raw) => TerritoryOptions.FromJson(raw).ToJson();

    protected override void ShowSettings(JsonObject settings)
    {
        var o = TerritoryOptions.FromJson(settings);
        PlaySettingsBar.Select(_size, Array.IndexOf(TerritoryOptions.Sizes, o.Columns));
        _target.Value = (decimal)Math.Round(o.TargetArea * 100);
        _lines.Value = o.MaxLines;
        _realTimeCheck.Checked = o.RealTime;
        PlaySettingsBar.Select(_bounce, o.BounceCount);
        PlaySettingsBar.Select(_patrol, o.PatrolCount);
        PlaySettingsBar.Select(_obstacles, o.ObstacleCount);
    }

    protected override JsonObject? ReadSettings(JsonObject current) => (TerritoryOptions.FromJson(current) with
    {
        Columns = TerritoryOptions.Sizes[Math.Clamp(PlaySettingsBar.Value(_size), 0, TerritoryOptions.Sizes.Length - 1)],
        TargetArea = (float)_target.Value / 100f, MaxLines = (int)_lines.Value, RealTime = _realTimeCheck.Checked,
        BounceCount = PlaySettingsBar.Value(_bounce), PatrolCount = PlaySettingsBar.Value(_patrol), ObstacleCount = PlaySettingsBar.Value(_obstacles),
    }).ToJson();

    protected override void OnImagesReady(Bitmap display, Bitmap? answer)
    {
        _imageSize = display.Size;
        _cover?.Dispose();
        _cover = answer != null ? new Bitmap(display) : Darken(display);   // 답안이 없으면 원본을 어둡게 가림
        _view.SetImages(answer ?? display, _cover);
    }

    static Bitmap Darken(Bitmap src)
    {
        var b = new Bitmap(src.Width, src.Height);
        using var g = Graphics.FromImage(b);
        using var attr = new ImageAttributes();
        float k = 0.12f;   // 흑백, 아주 어둡게
        attr.SetColorMatrix(new ColorMatrix([
            [0.3f * k, 0.3f * k, 0.3f * k, 0, 0], [0.59f * k, 0.59f * k, 0.59f * k, 0, 0], [0.11f * k, 0.11f * k, 0.11f * k, 0, 0],
            [0, 0, 0, 1, 0], [0.08f, 0.08f, 0.1f, 0, 1]]));
        g.DrawImage(src, new Rectangle(0, 0, src.Width, src.Height), 0, 0, src.Width, src.Height, GraphicsUnit.Pixel, attr);
        return b;
    }

    protected override void StartNew(PuzzleDocument puzzle, ulong seed)
    {
        var o = TerritoryOptions.FromJson(Settings);
        Use(new TerritoryGame(o.Grid(_imageSize.Width, _imageSize.Height), o, seed));
    }

    protected override bool Restore(PuzzleDocument puzzle, JsonObject state)
    {
        var o = TerritoryOptions.FromJson(Settings);
        var g = TerritoryGame.FromJson(state, o.Grid(_imageSize.Width, _imageSize.Height), o, Seed);
        if (g == null) return false;
        Use(g);
        return true;
    }

    /// <summary>판 쓰기: 설정 · 크기는 판에서 (실시간 타이머도 판 설정대로 켜고 끔)</summary>
    void Use(TerritoryGame game)
    {
        _game = game;
        _options = game.Options;
        _grid = game.Grid;
        _anim.Stop();
        _view.Done = 0; _view.ClaimFlash = 0; _view.HitFlash = 0;
        _view.SetGame(game);
        UpdateBanner();
        _realTime.Enabled = _options.RealTime && !game.IsOver;
    }

    void MoveToward(int target)
    {
        if (_game == null || _game.IsOver) return;
        for (int guard = 0; guard < 400 && _game.Player != target && !_game.IsOver; guard++)
        {
            var (pc, pr) = _grid.CellOf(_game.Player);
            var (tc, tr) = _grid.CellOf(target);
            int dx = Math.Sign(tc - pc), dy = Math.Sign(tr - pr);
            bool xFirst = Math.Abs(tc - pc) >= Math.Abs(tr - pr);
            var r = xFirst ? Try(dx, 0, 0, dy) : Try(0, dy, dx, 0);
            if (r is StepResult.Blocked or StepResult.Hit) break;
        }
        _view.Invalidate();
        AfterMove();
    }

    StepResult Try(int dx1, int dy1, int dx2, int dy2)
    {
        var r = dx1 != 0 || dy1 != 0 ? Step(dx1, dy1) : StepResult.Blocked;
        if (r == StepResult.Blocked && (dx2 != 0 || dy2 != 0)) r = Step(dx2, dy2);
        return r;
    }

    StepResult Step(int dx, int dy)
    {
        var r = _game!.Step(dx, dy);
        Feedback(r);
        return r;
    }

    void Feedback(StepResult r)
    {
        if (r == StepResult.Closed) { _view.ClaimFlash = 1; _anim.Start(); }
        if (r == StepResult.Hit) { _view.HitFlash = 1; _anim.Start(); }
        UpdateBanner();
    }

    void UpdateBanner()
    {
        _view.Banner = _game == null ? null : _game.IsLost ? "선을 모두 썼습니다 · 실행 취소 또는 게임 → 다시 시작" : null;
        if (_game?.IsOver == true) _realTime.Stop();
    }

    void RealTimeTick()
    {
        if (_game == null || _game.IsOver || !Visible || Form.ActiveForm != FindForm()) return;
        if (_game.Tick()) Feedback(StepResult.Hit);
        _view.Invalidate();
        if (_game.IsOver) AfterMove(); else RefreshStatus();
    }

    void Animate()
    {
        _view.ClaimFlash = Math.Max(0, _view.ClaimFlash - 0.06f);
        _view.HitFlash = Math.Max(0, _view.HitFlash - 0.05f);
        if (IsCompleted) _view.Done = Math.Min(1, _view.Done + 0.03f);
        if (_view.ClaimFlash <= 0 && _view.HitFlash <= 0 && (!IsCompleted || _view.Done >= 1)) _anim.Stop();
        _view.Invalidate();
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (_game == null || _game.IsOver) return base.ProcessCmdKey(ref msg, keyData);
        var (dx, dy) = keyData switch { Keys.Up => (0, -1), Keys.Down => (0, 1), Keys.Left => (-1, 0), Keys.Right => (1, 0), _ => (0, 0) };
        if (dx != 0 || dy != 0) Step(dx, dy);
        else if (keyData == Keys.Space && !_options.RealTime) { if (_game.Wait()) Feedback(StepResult.Hit); }
        else return base.ProcessCmdKey(ref msg, keyData);
        _view.Invalidate();
        AfterMove();
        return true;
    }

    protected override void OnCompletedChanged(bool completed)
    {
        if (completed) { _realTime.Stop(); _view.Banner = null; _anim.Start(); }
        else { _view.Done = 0; _view.Invalidate(); }
    }

    protected override JsonObject SaveState() => _game?.ToJson() ?? new JsonObject();
    protected override int Moves => _game?.Moves ?? 0;
    protected override bool Solved => _game?.IsWon ?? false;
    protected override bool CanUndo => _game?.CanUndo ?? false;

    protected override bool UndoMove()
    {
        bool ok = _game?.Undo() ?? false;
        UpdateBanner();
        _view.Invalidate();
        return ok;
    }

    protected override string ProgressText => _game == null ? "" :
        $"{_grid.Columns}×{_grid.Rows}   ·   차지 {_game.Ratio:P0} / 목표 {_options.TargetArea:P0}   ·   선 {_game.LinesUsed}/{_options.MaxLines}" +
        (_options.RealTime ? "   ·   실시간" : "");

    protected override void Dispose(bool disposing)
    {
        if (disposing) { _anim.Dispose(); _realTime.Dispose(); _cover?.Dispose(); }
        base.Dispose(disposing);
    }
}
