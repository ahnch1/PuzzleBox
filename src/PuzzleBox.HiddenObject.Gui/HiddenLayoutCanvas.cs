using System.Drawing.Drawing2D;
using PuzzleBox.Gui.Imaging;

namespace PuzzleBox.HiddenObject.Gui;

/// <summary>
/// 숨은그림 배치 화면: 배경 위 아이템 선택 · 끌어 이동, 휠 = 크기, Shift+휠 = 회전.
/// 외곽선 그리기: 클릭으로 점 추가, 더블클릭 · Enter로 마침, Esc로 취소.
/// 판정 영역 보기: 마스크 + 여유 반지름.
/// </summary>
public sealed class HiddenLayoutCanvas : Control
{
    Bitmap? _bg, _scaledBg;
    float _scale = 1;
    PointF _origin;
    PointF _dragOffset;
    bool _dragging;
    readonly List<PointF> _poly = new();

    public Func<IReadOnlyList<HiddenItem>> Items { get; set; } = () => [];
    /// <summary>보정 적용한 아이템 그림 (exact=false면 끄는 중이라 지난 결과를 써도 됨)</summary>
    public Func<HiddenItem, bool, Bitmap?> Processed { get; set; } = (_, _) => null;
    public Func<HiddenObjectOptions> Options { get; set; } = () => new();
    public int Selected { get; set; } = -1;
    public bool ShowHitAreas { get => _showHit; set { _showHit = value; Invalidate(); } }
    public bool DrawingOutline { get => _drawing; set { _drawing = value; _poly.Clear(); Cursor = value ? Cursors.Cross : Cursors.Default; Invalidate(); } }
    bool _showHit, _drawing;

    public event Action<int>? SelectionChanged;
    /// <summary>(번호, 바뀐 항목, 끝났는지 — 끝나면 색감 맞춤 다시 계산)</summary>
    public event Action<int, HiddenItem, bool>? ItemChanged;
    public event Action<List<double[]>>? OutlineFinished;

    public HiddenLayoutCanvas()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        BackColor = Color.FromArgb(40, 40, 52);
    }

    public Bitmap? Background { get => _bg; set { _bg = value; Rebuild(); } }

    protected override void OnResize(EventArgs e) { base.OnResize(e); Rebuild(); }

    void Rebuild()
    {
        _scaledBg?.Dispose(); _scaledBg = null;
        if (_bg == null || Width < 20 || Height < 20) { Invalidate(); return; }
        _scale = Math.Min((Width - 20f) / _bg.Width, (Height - 20f) / _bg.Height);
        int w = (int)(_bg.Width * _scale), h = (int)(_bg.Height * _scale);
        _origin = new PointF((Width - w) / 2f, (Height - h) / 2f);
        _scaledBg = ImageTools.Scale(_bg, w, h);
        Invalidate();
    }

    PointF ToImage(Point p) => new((p.X - _origin.X) / _scale, (p.Y - _origin.Y) / _scale);
    PointF ToScreen(double x, double y) => new((float)(x * _scale + _origin.X), (float)(y * _scale + _origin.Y));

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        if (_scaledBg == null) { TextRenderer.DrawText(g, "원본 이미지를 먼저 불러오세요", Theme.TitleFont, ClientRectangle, Theme.Muted, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter); return; }
        g.DrawImageUnscaled(_scaledBg, Point.Round(_origin));
        HiddenRenderer.Prepare(g);
        var items = Items();
        foreach (var (item, i) in items.Select((it, i) => (it, i)).OrderBy(t => t.it.Z))
        {
            if (item.IsOutline)
            {
                using var pen = new Pen(Color.FromArgb(220, 0, 200, 255), 2) { DashStyle = DashStyle.Dash };
                g.DrawPolygon(pen, item.Outline!.Select(p => ToScreen(p[0], p[1])).ToArray());
            }
            else if (Processed(item, !_dragging || i != Selected) is { } bmp) HiddenRenderer.Draw(g, bmp, item, _scale, _origin);
        }
        if (_showHit) PaintHitAreas(g, items);
        if (Selected >= 0 && Selected < items.Count)
        {
            var (x0, y0, x1, y1) = HitTester.Bounds(items[Selected]);
            var a = ToScreen(x0, y0); var b = ToScreen(x1, y1);
            using var sel = new Pen(Color.FromArgb(241, 196, 15), 2);
            g.DrawRectangle(sel, a.X, a.Y, b.X - a.X, b.Y - a.Y);
        }
        if (_poly.Count > 0)
        {
            var pts = _poly.Select(p => ToScreen(p.X, p.Y)).ToArray();
            using var pen = new Pen(Color.FromArgb(241, 196, 15), 2);
            if (pts.Length > 1) g.DrawLines(pen, pts);
            foreach (var p in pts) g.FillEllipse(Brushes.Gold, p.X - 4, p.Y - 4, 8, 8);
        }
        string help = _drawing ? "외곽선: 클릭 = 점 추가 · 더블클릭/Enter = 마침 · Esc = 취소" : "클릭: 선택 · 끌기: 이동 · 휠: 크기 · Shift+휠: 회전";
        TextRenderer.DrawText(g, help, Theme.UiFont, new Point(8, Height - 22), Color.White);
    }

    void PaintHitAreas(Graphics g, IReadOnlyList<HiddenItem> items)
    {
        var o = Options();
        using var fill = new SolidBrush(Color.FromArgb(70, 231, 76, 60));
        using var edge = new Pen(Color.FromArgb(200, 231, 76, 60), 1.5f);
        foreach (var item in items)
        {
            var (x0, y0, x1, y1) = HitTester.Bounds(item);
            double size = HitTester.Size(item);
            double pad = Math.Max(Math.Max(size * o.HitPadding, o.MinHitRadius - size / 2), 0);
            var a = ToScreen(x0 - pad, y0 - pad); var b = ToScreen(x1 + pad, y1 + pad);
            var r = RectangleF.FromLTRB(a.X, a.Y, b.X, b.Y);
            g.FillEllipse(fill, r);
            g.DrawEllipse(edge, r);
        }
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        Focus();
        if (_bg == null || e.Button != MouseButtons.Left) return;
        var p = ToImage(e.Location);
        if (_drawing) { _poly.Add(p); Invalidate(); return; }
        var items = Items();
        int hit = -1;
        foreach (var (item, i) in items.Select((it, i) => (it, i)).OrderByDescending(t => t.it.Z))
            if (HitTester.Inside(item, p.X, p.Y) || HitTester.Distance(item, p.X, p.Y) < 8 / _scale) { hit = i; break; }
        Selected = hit;
        SelectionChanged?.Invoke(hit);
        if (hit >= 0 && !items[hit].IsOutline)
        {
            _dragging = true;
            _dragOffset = new PointF((float)(items[hit].X - p.X), (float)(items[hit].Y - p.Y));
        }
        Invalidate();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (!_dragging || Selected < 0) return;
        var p = ToImage(e.Location);
        var item = Items()[Selected];
        ItemChanged?.Invoke(Selected, item with { X = Math.Clamp(p.X + _dragOffset.X, 0, _bg!.Width), Y = Math.Clamp(p.Y + _dragOffset.Y, 0, _bg.Height) }, false);
        Invalidate();
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (!_dragging) return;
        _dragging = false;
        if (Selected >= 0) ItemChanged?.Invoke(Selected, Items()[Selected], true);
        Invalidate();
    }

    protected override void OnMouseDoubleClick(MouseEventArgs e) { base.OnMouseDoubleClick(e); if (_drawing) FinishOutline(); }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (_drawing && keyData == Keys.Enter) { FinishOutline(); return true; }
        if (_drawing && keyData == Keys.Escape) { DrawingOutline = false; return true; }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    void FinishOutline()
    {
        var pts = _poly.Distinct().ToList();
        DrawingOutline = false;
        if (pts.Count >= 3) OutlineFinished?.Invoke(pts.Select(p => new double[] { Math.Round(p.X, 1), Math.Round(p.Y, 1) }).ToList());
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        var items = Items();
        if (Selected < 0 || Selected >= items.Count || items[Selected].IsOutline) return;
        var item = items[Selected];
        item = ModifierKeys.HasFlag(Keys.Shift)
            ? item with { Rotation = ((item.Rotation + (e.Delta > 0 ? 5 : -5)) % 360 + 540) % 360 - 180 }
            : item with { Scale = Math.Clamp(item.Scale * (e.Delta > 0 ? 1.05 : 1 / 1.05), 0.02, 8) };
        ItemChanged?.Invoke(Selected, item, true);
        Invalidate();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _scaledBg?.Dispose();
        base.Dispose(disposing);
    }
}
