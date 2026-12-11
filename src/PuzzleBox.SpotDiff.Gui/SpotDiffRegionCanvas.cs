using PuzzleBox.Gui.Imaging;

namespace PuzzleBox.SpotDiff.Gui;

/// <summary>
/// 다른 곳 편집 화면: 그림(원본/답안 전환) + 차이 강조 + 영역 타원.
/// 클릭: 선택 (Ctrl+클릭: 여러 개), 끌기: 선택 영역 이동, 빈 곳 끌기: 새 영역, Delete: 삭제
/// </summary>
public sealed class SpotDiffRegionCanvas : Control
{
    Bitmap? _scaledA, _scaledB, _heat;
    Size _imageSize;
    float _scale = 1;
    PointF _origin;
    Point _down;
    PointF? _rubber;
    bool _moving;

    public List<DiffRegion> Regions { get; set; } = new();
    public HashSet<int> Selected { get; } = new();
    public bool ShowAnswer { get => _showAnswer; set { _showAnswer = value; Invalidate(); } }
    bool _showAnswer;

    public event Action? Changed;

    public SpotDiffRegionCanvas()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        BackColor = Color.FromArgb(40, 40, 52);
    }

    Bitmap? _a, _b;
    public void SetImages(Bitmap a, Bitmap b) { _a = a; _b = b; _imageSize = a.Size; Rebuild(); }

    protected override void OnResize(EventArgs e) { base.OnResize(e); Rebuild(); }

    void Rebuild()
    {
        _scaledA?.Dispose(); _scaledB?.Dispose(); _heat?.Dispose();
        _scaledA = _scaledB = _heat = null;
        if (_a == null || _b == null || Width < 20 || Height < 20) return;
        _scale = Math.Min((Width - 20f) / _imageSize.Width, (Height - 20f) / _imageSize.Height);
        int w = (int)(_imageSize.Width * _scale), h = (int)(_imageSize.Height * _scale);
        _origin = new PointF((Width - w) / 2f, (Height - h) / 2f);
        _scaledA = ImageTools.Scale(_a, w, h);
        _scaledB = ImageTools.Scale(_b, w, h);
        // 차이 강조: 다른 픽셀을 빨갛게 (화면 크기 기준)
        var pa = PixelBuffer.From(_scaledA); var pb = PixelBuffer.From(_scaledB);
        var heat = new PixelBuffer(w, h);
        for (int p = 0; p < pa.Data.Length; p += 4)
        {
            int d = Math.Max(Math.Abs(pa.Data[p] - pb.Data[p]), Math.Max(Math.Abs(pa.Data[p + 1] - pb.Data[p + 1]), Math.Abs(pa.Data[p + 2] - pb.Data[p + 2])));
            if (d < 24) continue;
            heat.Data[p + 2] = 255; heat.Data[p + 3] = (byte)Math.Min(200, d * 2);
        }
        _heat = heat.ToBitmap();
        Invalidate();
    }

    PointF ToImage(Point p) => new((p.X - _origin.X) / _scale, (p.Y - _origin.Y) / _scale);
    RectangleF ToScreen(DiffRegion r) => new(_origin.X + (float)r.X * _scale, _origin.Y + (float)r.Y * _scale, (float)r.Width * _scale, (float)r.Height * _scale);

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        if (_scaledA == null) return;
        g.DrawImageUnscaled(_showAnswer ? _scaledB! : _scaledA, Point.Round(_origin));
        g.DrawImageUnscaled(_heat!, Point.Round(_origin));
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        for (int i = 0; i < Regions.Count; i++)
        {
            using var pen = new Pen(Selected.Contains(i) ? Color.FromArgb(241, 196, 15) : Color.FromArgb(46, 204, 113), Selected.Contains(i) ? 3 : 2);
            var r = ToScreen(Regions[i]);
            g.DrawRectangle(pen, r.X, r.Y, r.Width, r.Height);
            TextRenderer.DrawText(g, (i + 1).ToString(), Theme.UiBold, new Point((int)r.Right - 4, (int)r.Y - 14), Color.White);
        }
        if (_rubber is { } start)
        {
            var cur = PointToClient(Cursor.Position);
            using var pen = new Pen(Color.White, 1) { DashStyle = System.Drawing.Drawing2D.DashStyle.Dash };
            g.DrawEllipse(pen, RectangleF.FromLTRB(Math.Min(start.X, cur.X), Math.Min(start.Y, cur.Y), Math.Max(start.X, cur.X), Math.Max(start.Y, cur.Y)));
        }
        TextRenderer.DrawText(g, "빨강: 픽셀 차이 · 클릭: 선택(Ctrl: 여러 개) · 끌기: 이동 · 빈 곳 끌기: 새 영역 · Delete: 삭제", Theme.UiFont, new Point(8, Height - 22), Color.White);
    }

    int HitRegion(PointF img)
    {
        for (int i = Regions.Count - 1; i >= 0; i--) if (Regions[i].Contains(img.X, img.Y, 6 / _scale)) return i;
        return -1;
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        Focus();
        if (_scaledA == null || e.Button != MouseButtons.Left) return;
        _down = e.Location;
        int hit = HitRegion(ToImage(e.Location));
        if (hit < 0) { if (!ModifierKeys.HasFlag(Keys.Control)) Selected.Clear(); _rubber = e.Location; }
        else
        {
            if (ModifierKeys.HasFlag(Keys.Control)) { if (!Selected.Remove(hit)) Selected.Add(hit); }
            else { if (!Selected.Contains(hit)) { Selected.Clear(); Selected.Add(hit); } _moving = true; }
        }
        Changed?.Invoke();
        Invalidate();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (_rubber != null) { Invalidate(); return; }
        if (!_moving) return;
        double dx = (e.X - _down.X) / _scale, dy = (e.Y - _down.Y) / _scale;
        _down = e.Location;
        foreach (int i in Selected) Regions[i] = Regions[i] with { X = Regions[i].X + dx, Y = Regions[i].Y + dy };
        Invalidate();
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (_rubber is { } s)
        {
            _rubber = null;
            var a = ToImage(Point.Round(s)); var b = ToImage(e.Location);
            double w = Math.Abs(a.X - b.X), h = Math.Abs(a.Y - b.Y);
            if (w > 8 && h > 8)
            {
                Regions.Add(new DiffRegion(NewId(), Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), w, h));
                Selected.Clear(); Selected.Add(Regions.Count - 1);
            }
        }
        _moving = false;
        Changed?.Invoke();
        Invalidate();
    }

    public string NewId()
    {
        int n = 1;
        while (Regions.Any(r => r.Id == $"d{n}")) n++;
        return $"d{n}";
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.Delete) { DeleteSelected(); return true; }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    public void DeleteSelected()
    {
        foreach (int i in Selected.OrderDescending()) Regions.RemoveAt(i);
        Selected.Clear();
        Changed?.Invoke();
        Invalidate();
    }

    public void MergeSelected()
    {
        if (Selected.Count < 2) return;
        var merged = DiffExtractor.Merge(Selected.Select(i => Regions[i]).ToList(), Regions[Selected.Min()].Id);
        foreach (int i in Selected.OrderDescending()) Regions.RemoveAt(i);
        Regions.Add(merged);
        Selected.Clear(); Selected.Add(Regions.Count - 1);
        Changed?.Invoke();
        Invalidate();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { _scaledA?.Dispose(); _scaledB?.Dispose(); _heat?.Dispose(); }
        base.Dispose(disposing);
    }
}
