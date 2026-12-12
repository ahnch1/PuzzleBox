using PuzzleBox.Gui.Imaging;

namespace PuzzleBox.SpotDiff.Gui;

/// <summary>
/// 다른 곳 미리 보기 (읽기 전용): 그림(원본/답안 전환) + 차이 강조 + 추출된 영역 사각형과 번호.
/// 영역은 설정(차이 기준 · 최소 크기)으로 플레이할 때마다 다시 추출되므로 여기서 손으로 고치지 않음.
/// </summary>
public sealed class SpotDiffRegionCanvas : Control
{
    Bitmap? _scaledA, _scaledB, _heat;
    Size _imageSize;
    float _scale = 1;
    PointF _origin;

    public IReadOnlyList<DiffRegion> Regions { get => _regions; set { _regions = value; Invalidate(); } }
    IReadOnlyList<DiffRegion> _regions = [];
    public bool ShowAnswer { get => _showAnswer; set { _showAnswer = value; Invalidate(); } }
    bool _showAnswer;

    public SpotDiffRegionCanvas()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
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

    RectangleF ToScreen(DiffRegion r) => new(_origin.X + (float)r.X * _scale, _origin.Y + (float)r.Y * _scale, (float)r.Width * _scale, (float)r.Height * _scale);

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        if (_scaledA == null) return;
        g.DrawImageUnscaled(_showAnswer ? _scaledB! : _scaledA, Point.Round(_origin));
        g.DrawImageUnscaled(_heat!, Point.Round(_origin));
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        using var pen = new Pen(Color.FromArgb(46, 204, 113), 2);
        for (int i = 0; i < _regions.Count; i++)
        {
            var r = ToScreen(_regions[i]);
            g.DrawRectangle(pen, r.X, r.Y, r.Width, r.Height);
            TextRenderer.DrawText(g, (i + 1).ToString(), Theme.UiBold, new Point((int)r.Right - 4, (int)r.Y - 14), Color.White);
        }
        TextRenderer.DrawText(g, "빨강: 픽셀 차이 · 초록: 추출된 다른 곳 (차이 기준 · 최소 크기로 조절)", Theme.UiFont, new Point(8, Height - 22), Color.White);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { _scaledA?.Dispose(); _scaledB?.Dispose(); _heat?.Dispose(); }
        base.Dispose(disposing);
    }
}
