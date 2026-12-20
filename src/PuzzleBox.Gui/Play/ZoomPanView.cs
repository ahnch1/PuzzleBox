using System.Drawing.Drawing2D;

namespace PuzzleBox.Gui.Play;

/// <summary>
/// 확대 · 이동 그림 보기 (미로 · 지뢰찾기 · 컬러링 공용, 기획서 3.6 확대 · 이동).
///   휠: 커서 위치 기준 확대 · 축소 (ZoomLocked면 안 함), 끌기: 이동, 클릭(탭): ImageClicked(이미지 좌표)
///   PaintOverlay: 그림 위에 표시 (찾은 곳 동그라미 등) — ToScreen 또는 ImageTransform으로 좌표 변환
///   StrokeStart가 true를 돌려준 끌기는 이동 대신 그리기 (미로 경로): StrokeMove · StrokeEnd
/// </summary>
public sealed class ZoomPanView : Control, IZoomView
{
    Bitmap? _image;
    double _zoom = 1, _fit = 1;
    PointF _offset;              // 화면 = 이미지 × (fit × zoom) + offset
    Point _down, _last;
    bool _pressed, _dragging, _stroke;
    readonly Imaging.ScaledImageCache _cache = new();

    public event Action<PointF>? ImageClicked;
    /// <summary>오른쪽 클릭 (끌지 않았을 때): 깃발 등</summary>
    public event Action<PointF>? ImageRightClicked;
    public event Action<Graphics>? PaintOverlay;
    /// <summary>확대 · 이동이 바뀜 (두 그림 맞춰 움직이기)</summary>
    public event Action? ViewChanged;

    /// <summary>왼쪽 버튼을 누른 이미지 좌표. true면 이번 끌기는 그리기</summary>
    public Func<PointF, bool>? StrokeStart { get; set; }
    public event Action<PointF>? StrokeMove;
    public event Action? StrokeEnd;

    /// <summary>이미지 좌표 → 화면 (Graphics.Transform에 쓰면 이미지 좌표로 그릴 수 있음)</summary>
    public Matrix ImageTransform => new(ViewScale, 0, 0, ViewScale, _offset.X, _offset.Y);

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
    public double Zoom => _zoom;
    /// <summary>비율 고정: 휠로 확대하지 않음 (힌트로 옮길 때도 확대는 그대로)</summary>
    public bool ZoomLocked { get; set; }
    event Action? IZoomView.ZoomChanged { add => ViewChanged += value; remove => ViewChanged -= value; }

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

    /// <summary>같은 Image의 픽셀을 바꾼 뒤 (보기 위치는 그대로 두고 다시 그림)</summary>
    public void RefreshImage()
    {
        _cache.Reset();
        Invalidate();
    }

    public PointF ToScreen(double x, double y) => new((float)(x * ViewScale + _offset.X), (float)(y * ViewScale + _offset.Y));
    public PointF ToImage(Point p) => new((p.X - _offset.X) / ViewScale, (p.Y - _offset.Y) / ViewScale);

    /// <summary>이미지 좌표 (x, y)가 화면 가운데 오도록 (힌트)</summary>
    public void CenterOn(double x, double y, double zoom)
    {
        if (!ZoomLocked) _zoom = Math.Clamp(zoom, 1, MaxZoom);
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
        using (var m = ImageTransform) g.DrawImageUnscaled(_cache.Get(_image, m, ClientSize), 0, 0);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        PaintOverlay?.Invoke(g);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        Focus();
        if (e.Button == MouseButtons.Left && _image != null && StrokeStart?.Invoke(ToImage(e.Location)) == true) { _stroke = true; return; }
        _pressed = true; _dragging = false;
        _down = _last = e.Location;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (_stroke) { StrokeMove?.Invoke(ToImage(e.Location)); return; }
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
        if (_stroke) { _stroke = false; StrokeMove?.Invoke(ToImage(e.Location)); StrokeEnd?.Invoke(); return; }   // 놓은 자리까지 반영
        bool click = _pressed && !_dragging;
        _pressed = _dragging = false;
        if (!click || _image == null) return;
        var p = ToImage(e.Location);
        if (p.X < 0 || p.Y < 0 || p.X >= _image.Width || p.Y >= _image.Height) return;
        if (e.Button == MouseButtons.Left) ImageClicked?.Invoke(p);
        else if (e.Button == MouseButtons.Right) ImageRightClicked?.Invoke(p);
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        if (_image == null || ZoomLocked) return;
        ZoomAt(_zoom * (e.Delta > 0 ? 1.2 : 1 / 1.2), e.Location);
    }

    public void ZoomAt(double zoom, Point? anchor)
    {
        if (_image == null) return;
        var at = anchor ?? new Point(Width / 2, Height / 2);
        var before = ToImage(at);
        _zoom = Math.Clamp(zoom, 1, MaxZoom);
        _offset = new PointF((float)(at.X - before.X * ViewScale), (float)(at.Y - before.Y * ViewScale));
        Clamp();
        Invalidate();
        ViewChanged?.Invoke();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _cache.Dispose();
        base.Dispose(disposing);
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
