using System.Text.Json.Nodes;
using PuzzleBox.Core.Model;
using PuzzleBox.Gui.Imaging;
using PuzzleBox.Gui.Play;

namespace PuzzleBox.SpotDiff.Gui;

/// <summary>
/// 틀린그림 찾기 화면 (기획서 3.7): 원본 · 답안 두 그림 (가로형은 위아래, 그 밖에는 좌우),
/// 확대 · 이동은 두 그림이 함께, 어느 쪽을 눌러도 판정. 힌트 · 오답 감점.
/// 다른 곳은 파일에 저장하지 않고 판을 만들 때(StartNew · Restore) 원본 · 답안 차이로 설정에 따라 추출.
/// 맨 위 설정 줄: 차이 기준 · 최소 크기 · 감점 → '새 퍼즐'로 반영 (퍼즐 파일 설정과 다르면 저장할지 물어봄).
/// </summary>
public sealed class SpotDiffPage : PlayPageBase
{
    protected override string ModeId => SpotDiffMode.ModeId;
    readonly ZoomPanView _a = new(), _b = new();
    readonly TableLayoutPanel _layout;
    readonly System.Windows.Forms.Timer _fx = new() { Interval = 40 };
    readonly List<(PointF At, DateTime Until)> _wrong = new();
    readonly NumericUpDown _threshold, _minSize, _wrongPenalty, _hintPenalty;
    SpotDiffGame? _game;
    (int Threshold, int MinPixels, List<DiffRegion> Regions)? _extracted;   // 마지막 추출 결과 (같은 기준이면 다시 쓰기)
    (DiffRegion Region, DateTime Until)? _hint;
    bool _syncing, _noAnswer;

    public SpotDiffPage() : this(new TableLayoutPanel { Dock = DockStyle.Fill, BackColor = Color.FromArgb(28, 27, 46) }) { }

    SpotDiffPage(TableLayoutPanel layout) : base("틀린그림 찾기\n두 그림에서 다른 곳을 누르세요 · 휠: 확대 · 끌기: 이동 · Ctrl+H: 힌트", layout)
    {
        Text = "틀린그림 찾기";
        _layout = layout;
        foreach (var v in new[] { _a, _b })
        {
            v.Dock = DockStyle.Fill;
            v.Margin = new Padding(2);
            v.ImageClicked += OnTap;
            v.PaintOverlay += g => PaintMarks(g, v);
            v.ViewChanged += () => Sync(v);
        }
        _fx.Tick += (_, _) => TickEffects();

        var bar = new PlaySettingsBar();
        _threshold = bar.AddNumber("차이 기준", SpotDiffOptions.MinThreshold, SpotDiffOptions.MaxThreshold, SpotDiffOptions.MinThreshold, 5);
        _minSize = bar.AddNumber("최소 크기(px)", SpotDiffOptions.MinPixels, SpotDiffOptions.MaxPixels, SpotDiffOptions.MinPixels, 50);
        _wrongPenalty = bar.AddNumber("오답 감점(초)", 0, SpotDiffOptions.MaxWrongPenalty, 0, 5);
        _hintPenalty = bar.AddNumber("힌트 감점(초)", 0, SpotDiffOptions.MaxHintPenalty, 0, 5);
        bar.AddButton("새 퍼즐", NewShuffle);
        Controls.Add(bar);
    }


    static void Set(NumericUpDown n, double v) => n.Value = Math.Clamp((decimal)v, n.Minimum, n.Maximum);

    SpotDiffOptions Opts => SpotDiffOptions.FromJson(Settings);

    protected override JsonObject NormalizeSettings(JsonObject raw) => SpotDiffOptions.FromJson(raw).Normalized().ToJson();

    protected override void ShowSettings(JsonObject settings)
    {
        var o = SpotDiffOptions.FromJson(settings);
        Set(_threshold, o.DiffThreshold);
        Set(_minSize, o.MinRegionPixels);
        Set(_wrongPenalty, o.WrongPenaltySeconds);
        Set(_hintPenalty, o.HintPenaltySeconds);
    }

    protected override JsonObject? ReadSettings(JsonObject current) =>
        (SpotDiffOptions.FromJson(current) with
        {
            DiffThreshold = (int)_threshold.Value, MinRegionPixels = (int)_minSize.Value,
            WrongPenaltySeconds = (int)_wrongPenalty.Value, HintPenaltySeconds = (int)_hintPenalty.Value,
        }).ToJson();

    protected override bool CanReshuffle => false;

    protected override IEnumerable<ToolStripItem> GameMenuItems()
    {
        yield return new ToolStripMenuItem("힌트(&H)", null, (_, _) => ShowHint(), Keys.Control | Keys.H);
        yield return new ToolStripMenuItem("전체 보기(&F)", null, (_, _) => _a.ResetView(), Keys.Control | Keys.D0);
    }

    protected override string? Unplayable(PuzzleDocument puzzle) => puzzle.HasAnswer ? null :
        "답안 이미지가 없어 틀린그림 찾기로 플레이할 수 없습니다.\n에디터(Ctrl+E)에서 답안 이미지(다른 곳이 있는 그림)를 넣으세요.";

    // 틀린그림은 실루엣 없이 두 그림을 그대로
    protected override Bitmap CreateDisplay(PuzzleDocument puzzle, Bitmap original, Bitmap? answer) => new(original);

    /// <summary>지금 설정으로 다른 곳 추출 (원본 · 답안 크기가 다르면 없음)</summary>
    List<DiffRegion> Regions(SpotDiffOptions o)
    {
        o = o.Normalized();
        if (_extracted is { } e && e.Threshold == o.DiffThreshold && e.MinPixels == o.MinRegionPixels) return e.Regions;
        var regions = new List<DiffRegion>();
        if (OriginalImage is { } a && AnswerImage is { } b && a.Size == b.Size)
        {
            Cursor = Cursors.WaitCursor;
            try { regions = o.Extract(PixelBuffer.From(a).Data, PixelBuffer.From(b).Data, a.Width, a.Height); }
            finally { Cursor = Cursors.Default; }
        }
        _extracted = (o.DiffThreshold, o.MinRegionPixels, regions);
        return regions;
    }

    protected override void OnImagesReady(Bitmap display, Bitmap? answer)
    {
        _noAnswer = answer == null;
        _extracted = null;   // 새 퍼즐 이미지
        bool wide = display.Width > display.Height;
        _layout.SuspendLayout();
        _layout.Controls.Clear();
        _layout.ColumnStyles.Clear(); _layout.RowStyles.Clear();
        _layout.ColumnCount = wide ? 1 : 2;
        _layout.RowCount = wide ? 2 : 1;
        for (int i = 0; i < 2; i++)
            if (wide) _layout.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
            else _layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        _layout.Controls.Add(_a, 0, 0);
        _layout.Controls.Add(_b, wide ? 0 : 1, wide ? 1 : 0);
        _layout.ResumeLayout();
        _a.Image = display;
        _b.Image = answer;
    }

    void Sync(ZoomPanView from)
    {
        if (_syncing) return;
        _syncing = true;
        (from == _a ? _b : _a).ViewState = from.ViewState;
        _syncing = false;
    }

    protected override void OnCompletedChanged(bool completed) { _a.Invalidate(); _b.Invalidate(); }

    protected override void StartNew(PuzzleDocument puzzle, ulong seed)
    {
        var o = Opts;
        _game = new SpotDiffGame(o, Regions(o));
        _hint = null;
        _wrong.Clear();
    }

    protected override bool Restore(PuzzleDocument puzzle, JsonObject state)
    {
        var o = Opts;
        var game = SpotDiffGame.FromJson(state, o, Regions(o));
        if (game == null) return false;
        _game = game;
        _hint = null;
        _wrong.Clear();
        return true;
    }

    void OnTap(PointF p)
    {
        if (_game == null || IsCompleted || _noAnswer) return;
        var (result, region) = _game.Tap(p.X, p.Y);
        if (result == SpotDiffGame.Result.Wrong)
        {
            _wrong.Add((p, DateTime.Now.AddMilliseconds(700)));
            AddPenalty(TimeSpan.FromSeconds(_game.Options.WrongPenaltySeconds));
        }
        if (result == SpotDiffGame.Result.Found && _hint?.Region.Id == region!.Id) _hint = null;
        _fx.Start();
        AfterMove();
        _b.Invalidate();
    }

    void ShowHint()
    {
        if (_game == null || IsCompleted) return;
        var r = _game.Hint();
        if (r == null) return;
        _hint = (r, DateTime.Now.AddSeconds(3));
        AddPenalty(TimeSpan.FromSeconds(_game.Options.HintPenaltySeconds));
        _a.CenterOn(r.CenterX, r.CenterY, 1.5);
        _fx.Start();
    }

    void TickEffects()
    {
        var now = DateTime.Now;
        _wrong.RemoveAll(m => m.Until < now);
        if (_hint is { } h && h.Until < now) _hint = null;
        if (_wrong.Count == 0 && _hint == null) _fx.Stop();
        _a.Invalidate(); _b.Invalidate();
    }

    void PaintMarks(Graphics g, ZoomPanView v)
    {
        if (_game == null) return;
        using (var ok = new Pen(Color.FromArgb(46, 204, 113), 4))
            foreach (var r in _game.Regions.Where(r => _game.IsFound(r.Id))) g.DrawEllipse(ok, Ring(v, r, 1.45f));
        using (var red = new Pen(Color.FromArgb(231, 76, 60), 5))
            foreach (var (at, _) in _wrong)
            {
                var c = v.ToScreen(at.X, at.Y);
                g.DrawLine(red, c.X - 14, c.Y - 14, c.X + 14, c.Y + 14);
                g.DrawLine(red, c.X - 14, c.Y + 14, c.X + 14, c.Y - 14);
            }
        if (_hint is { } h)
        {
            float pulse = 1.9f + 0.3f * (float)Math.Sin(DateTime.Now.TimeOfDay.TotalMilliseconds / 120);
            using var pen = new Pen(Color.FromArgb(200, 241, 196, 15), 5) { DashStyle = System.Drawing.Drawing2D.DashStyle.Dash };
            g.DrawEllipse(pen, Ring(v, h.Region, pulse));
        }
        if (IsCompleted && v == _a)
            TextRenderer.DrawText(g, "모두 찾았습니다!", Theme.TitleFont, new Rectangle(0, 12, v.Width, 40), Color.FromArgb(46, 204, 113), TextFormatFlags.HorizontalCenter);
    }

    static RectangleF Ring(ZoomPanView v, DiffRegion r, float grow)
    {
        double rx = Math.Max(r.Width / 2 * grow, 14 / v.ViewScale), ry = Math.Max(r.Height / 2 * grow, 14 / v.ViewScale);
        var a = v.ToScreen(r.CenterX - rx, r.CenterY - ry);
        var b = v.ToScreen(r.CenterX + rx, r.CenterY + ry);
        return RectangleF.FromLTRB(a.X, a.Y, b.X, b.Y);
    }

    protected override JsonObject SaveState() => _game?.ToJson() ?? new JsonObject();
    protected override int Moves => _game?.Moves ?? 0;
    protected override bool Solved => _game?.IsSolved ?? false;
    protected override bool CanUndo => _game?.CanUndo ?? false;
    protected override bool UndoMove() { bool ok = _game?.Undo() ?? false; _b.Invalidate(); return ok; }
    protected override string ProgressText => _game == null ? "" : _noAnswer ? "답안 이미지가 없습니다 (에디터에서 답안을 넣으세요)" :
        _game.Regions.Count == 0 ? "다른 곳이 없습니다 (차이 기준 · 최소 크기를 낮춰 보세요)" : $"찾음 {_game.FoundCount}/{_game.Regions.Count}   ·   오답 {_game.Wrong}   ·   힌트 {_game.Hints}";

    protected override void Dispose(bool disposing)
    {
        if (disposing) _fx.Dispose();
        base.Dispose(disposing);
    }
}
