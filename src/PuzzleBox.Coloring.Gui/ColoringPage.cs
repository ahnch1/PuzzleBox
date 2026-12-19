using System.Text.Json.Nodes;
using PuzzleBox.Coloring.Brushes;
using PuzzleBox.Core;
using PuzzleBox.Core.Model;
using PuzzleBox.Gui.Play;

namespace PuzzleBox.Coloring.Gui;

/// <summary>
/// 컬러링 화면: 도안(이미지 · zip 도안집 · 퍼즐 파일)을 열어
///   채우기: 누른 곳(선으로 막힌 영역)을 팔레트 색으로 · 오른쪽 클릭: 스포이트
///   브러시: 펜 · 연필 · 붓 … 으로 덧칠 (오른쪽 끌기: 이동, 휠: 확대)
/// 진행 파일에는 칠한 기록만 저장하고, 열 때 기록을 차례로 다시 그린다.
/// 맨 위 설정 줄: 도안 열기 · 선 인식 기준 · 번짐 · 새로 칠하기 · 그림 저장
/// </summary>
public sealed partial class ColoringPage : PlayPageBase
{
    /// <summary>실행 취소용 조각을 메모리에 두는 한도 (넘으면 오래된 것부터 버리고, 그 뒤 취소는 기록을 다시 그림)</summary>
    const long PatchBudget = 256L * 1024 * 1024;

    protected override string ModeId => ColoringMode.ModeId;
    readonly ZoomPanView _zoom = new() { Dock = DockStyle.Fill, MaxZoom = 16 };
    readonly ColoringToolPanel _tools = new() { Dock = DockStyle.Right };
    readonly NumericUpDown _threshold, _bleed;
    ColoringCanvas? _canvas;
    LineArt? _art;
    ColoringOptions _options = new();
    ColoringGame? _game;
    readonly List<CanvasPatch?> _patches = new();   // 기록과 짝 (null: 메모리에 없음)
    ColorPalette _palette = new(ColoringToolPanel.StartColors);   // 새 도안에 넘겨줄 팔레트 (마지막으로 쓴 것)
    int _selected;
    List<int>? _live;                // 그리는 중인 붓질 (x, y, ms)
    long _liveStart;
    ulong _liveSeed;
    Point? _hover;

    public ColoringPage() : this(new Panel()) { }

    ColoringPage(Panel host) : base("컬러링\n도안 이미지(png · jpg)나 도안 zip을 열어 색칠하세요\n위의 '도안 열기' 또는 게임 › 도안 열기 (Ctrl+Shift+O)", host)
    {
        Text = "컬러링";
        host.Controls.Add(_zoom);
        host.Controls.Add(_tools);
        var bar = new PlaySettingsBar();
        bar.AddButton("도안 열기…", OpenDesign);
        _threshold = bar.AddNumber("선 인식 (밝기)", ColoringOptions.MinThreshold, ColoringOptions.MaxThreshold, 160, 10);
        _bleed = bar.AddNumber("번짐", 0, ColoringOptions.MaxBleed, 1);
        bar.AddButton("새로 칠하기", Repaint);
        bar.AddButton("그림 저장…", SavePicture);
        Controls.Add(bar);

        _zoom.ImageClicked += Fill;
        _zoom.ImageRightClicked += p => { if (_canvas != null) _tools.PickOrAdd(_canvas.ColorAt((int)p.X, (int)p.Y)); };
        _zoom.StrokeStart = BeginStroke;
        _zoom.StrokeMove += p => { if (_live == null) return; AddPoint(p); _zoom.Invalidate(); };
        _zoom.StrokeEnd += EndStroke;
        _zoom.PaintOverlay += PaintOverlay;
        _zoom.MouseMove += (_, e) => { if (_tools.Tool == ColoringTool.Brush) { _hover = e.Location; _zoom.Invalidate(); } };
        _zoom.MouseLeave += (_, _) => { _hover = null; _zoom.Invalidate(); };
        _tools.ToolChanged += () => { _zoom.Cursor = _tools.Tool == ColoringTool.Brush ? Cursors.Cross : Cursors.Hand; _hover = null; RefreshStatus(); };
        _tools.ColorPicked += i => { if (_game != null) _game.Selected = i; _selected = i; };
        _tools.PaletteEdited += () => { if (_game != null) _palette = _game.Palette.Clone(); };
        _tools.BookPageSelected += OpenBookPage;
        _zoom.Cursor = Cursors.Hand;
        _tools.Bind(_palette, 0);
    }

    protected override bool CanReshuffle => false;

    protected override IEnumerable<ToolStripItem> GameMenuItems() =>
    [
        new ToolStripMenuItem("다시 실행(&Y)", null, (_, _) => Redo(), Keys.Control | Keys.Y),
        new ToolStripSeparator(),
        new ToolStripMenuItem("도안 열기(&O)…", null, (_, _) => OpenDesign(), Keys.Control | Keys.Shift | Keys.O),
        new ToolStripMenuItem("이전 도안", null, (_, _) => StepBook(-1), Keys.Control | Keys.PageUp),
        new ToolStripMenuItem("다음 도안", null, (_, _) => StepBook(1), Keys.Control | Keys.PageDown),
        new ToolStripMenuItem("그림 저장(&S)…", null, (_, _) => SavePicture(), Keys.Control | Keys.Shift | Keys.S),
    ];

    protected override Bitmap CreateDisplay(PuzzleDocument puzzle, Bitmap original, Bitmap? answer) => new(original);

    protected override JsonObject NormalizeSettings(JsonObject raw) => ColoringOptions.FromJson(raw).ToJson();

    protected override void ShowSettings(JsonObject settings)
    {
        var o = ColoringOptions.FromJson(settings);
        _threshold.Value = o.LineThreshold;
        _bleed.Value = o.Bleed;
    }

    protected override JsonObject? ReadSettings(JsonObject current) =>
        (ColoringOptions.FromJson(current) with { LineThreshold = (int)_threshold.Value, Bleed = (int)_bleed.Value }).ToJson();

    protected override void OnImagesReady(Bitmap display, Bitmap? answer)
    {
        ClearPatches();
        _canvas?.Dispose();
        _canvas = new ColoringCanvas(OriginalImage ?? display);
        _art = null;
        _zoom.Image = _canvas.Composite;
        SyncBookSelection();
    }

    /// <summary>설정의 선 인식 기준으로 영역 나누기 (기준이 같으면 그대로)</summary>
    void UseOptions()
    {
        _options = ColoringOptions.FromJson(Settings);
        if (_canvas != null && (_art == null || _art.Threshold != _options.LineThreshold))
            _art = LineArt.Build(_canvas.Luminance, _canvas.Width, _canvas.Height, _options.LineThreshold);
    }

    protected override void StartNew(PuzzleDocument puzzle, ulong seed)
    {
        UseOptions();
        Use(new ColoringGame(_palette.Clone(), _selected));
        Replay();
    }

    protected override bool Restore(PuzzleDocument puzzle, JsonObject state)
    {
        if (_canvas == null || ColoringGame.FromJson(state, _canvas.Width, _canvas.Height) is not { } g) return false;
        UseOptions();
        Use(g);
        Replay();
        return true;
    }

    void Use(ColoringGame game)
    {
        _game = game;
        _palette = game.Palette.Clone();
        _selected = game.Selected;
        _tools.Bind(game.Palette, game.Selected);
    }

    /// <summary>모두 지우고 기록을 차례로 다시 그림</summary>
    void Replay()
    {
        if (_canvas == null || _art == null || _game == null) return;
        Cursor = Cursors.WaitCursor;
        try
        {
            ClearPatches();
            _canvas.Clear(compose: false);
            var needed = _game.NeededForReplay(_art);
            for (int i = 0; i < needed.Length; i++)
            {
                if (needed[i]) _canvas.Apply(_game.Ops[i], _art, _options.Bleed, undo: false, compose: false);
                _patches.Add(null);
            }
            _canvas.ComposeAll();
        }
        finally { Cursor = Cursors.Default; }
        _zoom.RefreshImage();
    }

    /// <summary>칠하기 한 번 (실행 취소 조각과 함께)</summary>
    void Do(ColoringOp op, bool record = true)
    {
        if (_canvas == null || _art == null || _game == null) return;
        var patch = _canvas.Apply(op, _art, _options.Bleed, undo: true);
        if (record) _game.Add(op);
        _patches.Add(patch);
        TrimPatches();
        _zoom.RefreshImage();
        AfterMove();
    }

    void Fill(PointF p)
    {
        if (_game == null || _art == null || _tools.Tool != ColoringTool.Fill) return;
        int x = (int)p.X, y = (int)p.Y;
        if (_art.RegionAt(x, y) == LineArt.Line) return;
        Do(ColoringOp.Fill(x, y, _game.CurrentColor));
    }

    bool BeginStroke(PointF p)
    {
        if (_game == null || _tools.Tool != ColoringTool.Brush) return false;
        _live = new List<int>(256);
        _liveStart = Environment.TickCount64;
        _liveSeed = SeededRandom.NewSeed();
        AddPoint(p);
        return true;
    }

    void AddPoint(PointF p)
    {
        _live!.Add((int)Math.Round(p.X));
        _live.Add((int)Math.Round(p.Y));
        _live.Add((int)Math.Min(int.MaxValue, Environment.TickCount64 - _liveStart));
    }

    void EndStroke()
    {
        if (_live == null || _game == null) return;
        var points = _live.ToArray();
        _live = null;
        Do(ColoringOp.Stroke(_tools.Brush, _game.CurrentColor, _tools.BrushWidth, _tools.OverLines, _liveSeed, points));
    }

    void PaintOverlay(Graphics g)
    {
        if (_live != null && _game != null)
        {
            var state = g.Save();
            using (var m = _zoom.ImageTransform) g.Transform = m;
            BrushPainter.DrawPreview(g, _tools.Brush, _game.CurrentColor, _tools.BrushWidth, _live, _liveSeed);
            g.Restore(state);
        }
        if (_hover is { } h && _tools.Tool == ColoringTool.Brush && _canvas != null)
        {   // 브러시 크기 표시
            float r = Math.Max(2, _tools.BrushWidth * _zoom.ViewScale / 2);
            using var pen = new Pen(Color.FromArgb(160, 60, 60, 60), 1);
            g.DrawEllipse(pen, h.X - r, h.Y - r, 2 * r, 2 * r);
        }
    }

    protected override bool UndoMove()
    {
        if (_game?.Undo() == null) return false;
        var patch = _patches.Count > 0 ? _patches[^1] : null;
        if (_patches.Count > 0) _patches.RemoveAt(_patches.Count - 1);
        if (patch != null && _canvas != null)
        {
            _canvas.Restore(patch);
            patch.Dispose();
            _zoom.RefreshImage();
        }
        else Replay();
        return true;
    }

    void Redo()
    {
        if (IsCompleted || _game?.Redo() is not { } op) return;
        Do(op, record: false);
    }

    void ClearPatches()
    {
        foreach (var p in _patches) p?.Dispose();
        _patches.Clear();
    }

    void TrimPatches()
    {
        long total = _patches.Sum(p => p?.Bytes ?? 0);
        for (int i = 0; i < _patches.Count && total > PatchBudget; i++)
        {
            if (_patches[i] is not { } p) continue;
            total -= p.Bytes;
            p.Dispose();
            _patches[i] = null;
        }
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (_zoom.Focused && _game != null)
        {
            switch (keyData)
            {
                case Keys.F: _tools.Tool = ColoringTool.Fill; _zoom.Cursor = Cursors.Hand; RefreshStatus(); return true;
                case Keys.B: _tools.Tool = ColoringTool.Brush; _zoom.Cursor = Cursors.Cross; RefreshStatus(); return true;
                case Keys.OemOpenBrackets: _tools.StepWidth(-1); _zoom.Invalidate(); return true;
                case Keys.OemCloseBrackets: _tools.StepWidth(1); _zoom.Invalidate(); return true;
            }
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    protected override JsonObject SaveState() => _game?.ToJson() ?? new JsonObject();
    protected override int Moves => _game?.Ops.Count ?? 0;
    protected override bool Solved => false;   // 끝이 없는 놀이
    protected override bool CanUndo => _game?.CanUndo ?? false;
    protected override void OnCompletedChanged(bool completed) { }

    protected override string ProgressText => _game == null || _canvas == null ? "" :
        $"{_canvas.Width}×{_canvas.Height}   ·   영역 {_art?.RegionCount ?? 0}   ·   채우기 {_game.Fills}   ·   붓질 {_game.Strokes}   ·   " +
        (_tools.Tool == ColoringTool.Fill ? "채우기 (F)" : $"브러시 (B): {BrushCatalog.Get(_tools.Brush).Name}");

    protected override void Dispose(bool disposing)
    {
        if (disposing) { ClearPatches(); _canvas?.Dispose(); }
        base.Dispose(disposing);
    }
}
