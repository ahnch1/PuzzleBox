using System.Drawing.Drawing2D;

namespace PuzzleBox.Gui.Play;

/// <summary>
/// 확대 · 이동 그림 보기 (숨은그림 · 틀린그림 공용, 기획서 3.6 확대 · 이동).
///   휠: 커서 위치 기준 확대 · 축소, 끌기: 이동, 클릭(탭): ImageClicked(이미지 좌표)
///   PaintOverlay: 그림 위에 표시 (찾은 곳 동그라미 등) — ToScreen으로 좌표 변환
/// </summary>
public sealed class ZoomPanView : Control
{
    Bitmap? _image;
    double _zoom = 1, _fit = 1;
    PointF _offset;              // 화면 = 이미지 × (fit × zoom) + offset
    Point _down, _last;
    bool _pressed, _dragging;

    public event Action<PointF>? ImageClicked;
    public event Action<Graphics>? PaintOverlay;
    /// <summary>확대 · 이동이 바뀜 (두 그림 맞춰 움직이기)</summary>
    public event Action? ViewChanged;

    /// <summary>확대 · 위치 (다른 보기와 맞출 때). 설정해도 ViewChanged는 일어나지 않음</summary>
    public (double Zoom, PointF Offset) ViewState
    {
        get => (_zoom, _offset);
        set { _zoom = Math.Clamp(value.Zoom, 1, MaxZoom); _offset = value.Offset; Clamp(); Invalidate(); }
    }

    public ZoomPanView()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        BackColor = Color.FromArgb(40, 40, 52);
    }

    public Bitmap? Image { get => _image; set { _image = value; ResetView(); } }
    /// <summary>이미지 1px이 화면 몇 px인지</summary>
    public float ViewScale => (float)(_fit * _zoom);
    public double MaxZoom { get; set; } = 8;

    public void ResetView()
    {
        _zoom = 1;
        if (_image != null && Width > 0 && Height > 0)
        {
            _fit = Math.Min((double)Width / _image.Width, (double)Height / _image.Height);
            _offset = new PointF((float)(Width - _image.Width * _fit) / 2, (float)(Height - _image.Height * _fit) / 2);
        }
        Invalidate();
        ViewChanged?.Invoke();
    }

    public PointF ToScreen(double x, double y) => new((float)(x * ViewScale + _offset.X), (float)(y * ViewScale + _offset.Y));
    public PointF ToImage(Point p) => new((p.X - _offset.X) / ViewScale, (p.Y - _offset.Y) / ViewScale);

    /// <summary>이미지 좌표 (x, y)가 화면 가운데 오도록 (힌트)</summary>
    public void CenterOn(double x, double y, double zoom)
    {
        _zoom = Math.Clamp(zoom, 1, MaxZoom);
        _offset = new PointF((float)(Width / 2.0 - x * ViewScale), (float)(Height / 2.0 - y * ViewScale));
        Clamp();
        Invalidate();
        ViewChanged?.Invoke();
    }

    protected override void OnResize(EventArgs e) { base.OnResize(e); ResetView(); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        if (_image == null) return;
        g.InterpolationMode = ViewScale < 1 ? InterpolationMode.HighQualityBilinear : InterpolationMode.NearestNeighbor;
        g.PixelOffsetMode = PixelOffsetMode.Half;
        g.DrawImage(_image, _offset.X, _offset.Y, _image.Width * ViewScale, _image.Height * ViewScale);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        PaintOverlay?.Invoke(g);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        Focus();
        _pressed = true; _dragging = false;
        _down = _last = e.Location;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (!_pressed) return;
        if (!_dragging && (Math.Abs(e.X - _down.X) > 6 || Math.Abs(e.Y - _down.Y) > 6)) _dragging = true;
        if (!_dragging) return;
        _offset = new PointF(_offset.X + e.X - _last.X, _offset.Y + e.Y - _last.Y);
        _last = e.Location;
        Clamp();
        Invalidate();
        ViewChanged?.Invoke();
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        bool click = _pressed && !_dragging && e.Button == MouseButtons.Left;
        _pressed = _dragging = false;
        if (!click || _image == null) return;
        var p = ToImage(e.Location);
        if (p.X >= 0 && p.Y >= 0 && p.X < _image.Width && p.Y < _image.Height) ImageClicked?.Invoke(p);
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        if (_image == null) return;
        var before = ToImage(e.Location);
        _zoom = Math.Clamp(_zoom * (e.Delta > 0 ? 1.2 : 1 / 1.2), 1, MaxZoom);
        _offset = new PointF((float)(e.X - before.X * ViewScale), (float)(e.Y - before.Y * ViewScale));
        Clamp();
        Invalidate();
        ViewChanged?.Invoke();
    }

    /// <summary>그림이 화면 밖으로 다 나가지 않게 (작으면 가운데)</summary>
    void Clamp()
    {
        if (_image == null) return;
        float w = _image.Width * ViewScale, h = _image.Height * ViewScale;
        float x = w <= Width ? (Width - w) / 2 : Math.Clamp(_offset.X, Width - w, 0);
        float y = h <= Height ? (Height - h) / 2 : Math.Clamp(_offset.Y, Height - h, 0);
        _offset = new PointF(x, y);
    }
}
