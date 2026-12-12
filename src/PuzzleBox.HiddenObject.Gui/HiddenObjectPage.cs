using System.Text.Json.Nodes;
using PuzzleBox.Core.Model;
using PuzzleBox.Gui.Imaging;
using PuzzleBox.Gui.Play;

namespace PuzzleBox.HiddenObject.Gui;

/// <summary>
/// 숨은그림 찾기 화면 (기획서 3.6): 확대 · 이동, 탭으로 찾기, 찾을 목록, 힌트(감점), 오답 감점.
/// 플레이 그림 = 배경 + 아이템 합성 (메모리에서만).
/// </summary>
public sealed class HiddenObjectPage : PlayPageBase
{
    protected override string ModeId => HiddenObjectMode.ModeId;
    readonly ZoomPanView _view;
    readonly FindListView _list;
    readonly System.Windows.Forms.Timer _fx = new() { Interval = 40 };
    readonly List<(PointF At, DateTime Until)> _wrongMarks = new();
    HiddenObjectOptions _options = new();
    HiddenObjectGame? _game;
    (HiddenItem Item, DateTime Until)? _hint;
    string? _flash;   // 방금 찾은 항목 (목록에서 누르면 그 위치)

    public HiddenObjectPage() : this(new ZoomPanView(), new FindListView()) { }

    HiddenObjectPage(ZoomPanView view, FindListView list) : base("숨은그림 찾기\n탭: 찾기 · 휠: 확대 · 끌기: 이동 · Ctrl+H: 힌트", BuildLayout(view, list))
    {
        Text = "숨은그림 찾기";
        _view = view; _list = list;
        _view.ImageClicked += OnTap;
        _view.PaintOverlay += PaintMarks;
        _list.EntryClicked += id =>
        {
            var item = _options.ItemList.FirstOrDefault(i => i.Id == id);
            if (item == null || _game == null || !_game.IsFound(id)) return;
            _view.CenterOn(item.X, item.Y, 2);
            _flash = id;
        };
        _fx.Tick += (_, _) => TickEffects();
    }

    static Control BuildLayout(ZoomPanView view, FindListView list)
    {
        var panel = new Panel();
        view.Dock = DockStyle.Fill;
        panel.Controls.Add(view);
        panel.Controls.Add(list);
        return panel;
    }

    protected override bool CanReshuffle => false;

    protected override IEnumerable<ToolStripItem> GameMenuItems()
    {
        yield return new ToolStripMenuItem("힌트(&H)", null, (_, _) => ShowHint(), Keys.Control | Keys.H);
        yield return new ToolStripMenuItem("전체 보기(&F)", null, (_, _) => _view.ResetView(), Keys.Control | Keys.D0);
    }

    protected override string? Unplayable(PuzzleDocument puzzle) =>
        HiddenObjectOptions.FromJson(Options(puzzle)).ItemList.Count > 0 ? null :
        "이 퍼즐에는 숨은그림 아이템이 없습니다.\n에디터(Ctrl+E) › 퍼즐 종류: 숨은그림 찾기에서 아이템을 배치하거나 외곽선으로 등록하세요.";

    protected override Bitmap CreateDisplay(PuzzleDocument puzzle, Bitmap original, Bitmap? answer)
    {
        _options = HiddenObjectOptions.FromJson(Options(puzzle));
        return HiddenRenderer.Compose(original, _options.ItemList, puzzle.Assets);
    }

    protected override void OnImagesReady(Bitmap display, Bitmap? answer)
    {
        _view.Image = display;
        var entries = new List<FindListView.Entry>();
        foreach (var item in _options.ItemList)
        {
            Bitmap? color = null, shadow = null;
            if (item.Asset != null && Puzzle!.Assets.TryGetValue(item.Asset, out var png))
            {
                using var src = ImageTools.Load(png);
                color = ImageTools.Thumbnail(src, 104);
                shadow = Shadow(color);
            }
            entries.Add(new FindListView.Entry(item.Id, string.IsNullOrWhiteSpace(item.Name) ? "(이름 없음)" : item.Name, color, shadow));
        }
        _list.SetEntries(entries, id => _game?.IsFound(id) ?? false);
    }

    /// <summary>못 찾은 아이템 썸네일: 모양만 (짙은 단색)</summary>
    static Bitmap Shadow(Bitmap color)
    {
        var buf = PixelBuffer.From(color);
        for (int p = 0; p < buf.Data.Length; p += 4) { buf.Data[p] = 72; buf.Data[p + 1] = 52; buf.Data[p + 2] = 44; }
        return buf.ToBitmap();
    }

    protected override void OnCompletedChanged(bool completed) { _view.Invalidate(); _list.Invalidate(); }

    protected override void StartNew(PuzzleDocument puzzle, ulong seed) => _game = new HiddenObjectGame(_options);

    protected override bool Restore(PuzzleDocument puzzle, JsonObject state)
    {
        _game = HiddenObjectGame.FromJson(state, _options);
        return true;
    }

    void OnTap(PointF p)
    {
        if (_game == null || IsCompleted) return;
        var (result, item) = _game.Tap(p.X, p.Y);
        if (result == HiddenObjectGame.Result.Wrong)
        {
            _wrongMarks.Add((p, DateTime.Now.AddMilliseconds(700)));
            AddPenalty(TimeSpan.FromSeconds(_options.WrongPenaltySeconds));
        }
        if (result == HiddenObjectGame.Result.Found && _hint?.Item.Id == item!.Id) _hint = null;
        _fx.Start();
        _list.Invalidate();
        AfterMove();
    }

    void ShowHint()
    {
        if (_game == null || IsCompleted) return;
        var item = _game.Hint();
        if (item == null) return;
        _hint = (item, DateTime.Now.AddSeconds(3));
        AddPenalty(TimeSpan.FromSeconds(_options.HintPenaltySeconds));
        _view.CenterOn(item.X, item.Y, 1.5);
        _fx.Start();
    }

    void TickEffects()
    {
        var now = DateTime.Now;
        _wrongMarks.RemoveAll(m => m.Until < now);
        if (_hint is { } h && h.Until < now) _hint = null;
        if (_wrongMarks.Count == 0 && _hint == null) _fx.Stop();
        _view.Invalidate();
    }

    void PaintMarks(Graphics g)
    {
        if (_game == null) return;
        foreach (var item in _options.ItemList.Where(i => _game.IsFound(i.Id)))
        {
            var r = Ring(item, 1.15f);
            using var pen = new Pen(item.Id == _flash ? Color.FromArgb(241, 196, 15) : Color.FromArgb(46, 204, 113), 4);
            g.DrawEllipse(pen, r);
        }
        using (var red = new Pen(Color.FromArgb(231, 76, 60), 5))
            foreach (var (at, _) in _wrongMarks)
            {
                var c = _view.ToScreen(at.X, at.Y);
                g.DrawLine(red, c.X - 14, c.Y - 14, c.X + 14, c.Y + 14);
                g.DrawLine(red, c.X - 14, c.Y + 14, c.X + 14, c.Y - 14);
            }
        if (_hint is { } h)
        {
            float pulse = 1.6f + 0.25f * (float)Math.Sin(DateTime.Now.TimeOfDay.TotalMilliseconds / 120);
            using var pen = new Pen(Color.FromArgb(200, 241, 196, 15), 5) { DashStyle = System.Drawing.Drawing2D.DashStyle.Dash };
            g.DrawEllipse(pen, Ring(h.Item, pulse));
        }
        if (IsCompleted)
            TextRenderer.DrawText(g, "모두 찾았습니다!", Theme.TitleFont, new Rectangle(0, 12, _view.Width, 40), Color.FromArgb(46, 204, 113), TextFormatFlags.HorizontalCenter);
    }

    RectangleF Ring(HiddenItem item, float grow)
    {
        var (x0, y0, x1, y1) = HitTester.Bounds(item);
        double cx = (x0 + x1) / 2, cy = (y0 + y1) / 2;
        double r = Math.Max(Math.Max(x1 - x0, y1 - y0) / 2 * grow, 12 / _view.ViewScale);
        var a = _view.ToScreen(cx - r, cy - r);
        var b = _view.ToScreen(cx + r, cy + r);
        return RectangleF.FromLTRB(a.X, a.Y, b.X, b.Y);
    }

    protected override JsonObject SaveState() => _game?.ToJson() ?? new JsonObject();
    protected override int Moves => _game?.Moves ?? 0;
    protected override bool Solved => _game?.IsSolved ?? false;
    protected override bool CanUndo => _game?.CanUndo ?? false;
    protected override bool UndoMove() { bool ok = _game?.Undo() ?? false; _list.Invalidate(); return ok; }
    protected override string ProgressText => _game == null ? "" :
        _game.Items.Count == 0 ? "찾을 항목이 없습니다 (에디터에서 추가)" : $"찾음 {_game.FoundCount}/{_game.Items.Count}   ·   오답 {_game.Wrong}   ·   힌트 {_game.Hints}";

    protected override void Dispose(bool disposing)
    {
        if (disposing) _fx.Dispose();
        base.Dispose(disposing);
    }
}
