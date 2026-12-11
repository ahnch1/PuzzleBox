using System.Drawing.Drawing2D;
using PuzzleBox.Core.Grid;
using PuzzleBox.Gui.Imaging;

namespace PuzzleBox.Gui.Editor;

/// <summary>
/// 에디터 미리보기: 잘라낸 결과 + 격자. 끌어서 위치 이동, 휠로 확대 · 축소.
/// 바뀔 때마다 화면 크기로만 잘라 그리므로 큰 이미지도 가볍다.
/// </summary>
public sealed class CropPreview : Control
{
    Image? _source;
    Bitmap? _preview;
    double _aspect = 1;
    CropView _view = CropView.Center;
    GridSize? _grid;
    Point _last;
    bool _dragging;

    public event Action? ViewChanged;

    public CropPreview()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        BackColor = Color.FromArgb(40, 40, 52);
        Cursor = Cursors.SizeAll;
    }

    public CropView View { get => _view; set { _view = value; Rebuild(); } }
    public GridSize? Grid { get => _grid; set { _grid = value; Invalidate(); } }

    public void SetSource(Image? source, double aspect)
    {
        _source = source; _aspect = aspect;
        Rebuild();
    }

    Rectangle Area()
    {
        const int M = 12;
        double w = Width - 2 * M, h = Height - 2 * M;
        if (w / h > _aspect) w = h * _aspect; else h = w / _aspect;
        return new Rectangle((Width - (int)w) / 2, (Height - (int)h) / 2, Math.Max(1, (int)w), Math.Max(1, (int)h));
    }

    void Rebuild()
    {
        _preview?.Dispose(); _preview = null;
        if (_source != null && Width > 30 && Height > 30)
        {
            var a = Area();
            _preview = ImageTools.Crop(_source, _aspect, _view, a.Width, a.Height);
        }
        Invalidate();
    }

    protected override void OnResize(EventArgs e) { base.OnResize(e); Rebuild(); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        if (_preview == null)
        {
            TextRenderer.DrawText(g, "원본 이미지를 불러오세요", Theme.TitleFont, ClientRectangle, Theme.Muted, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            return;
        }
        var a = Area();
        g.DrawImageUnscaled(_preview, a.Location);
        if (_grid is { } grid)
        {
            g.SmoothingMode = SmoothingMode.None;
            using var pen = new Pen(Color.FromArgb(160, 255, 255, 255));
            for (int c = 1; c < grid.Columns; c++) { int x = a.X + a.Width * c / grid.Columns; g.DrawLine(pen, x, a.Y, x, a.Bottom); }
            for (int r = 1; r < grid.Rows; r++) { int y = a.Y + a.Height * r / grid.Rows; g.DrawLine(pen, a.X, y, a.Right, y); }
        }
        TextRenderer.DrawText(g, $"확대 {_view.Zoom * 100:0}%  ·  끌기: 이동  ·  휠: 확대", Theme.UiFont, new Point(8, Height - 22), Color.White);
    }

    protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); Focus(); _dragging = e.Button == MouseButtons.Left; _last = e.Location; }
    protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); _dragging = false; }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (!_dragging || _source == null) return;
        // 미리보기에서 끈 거리 → 원본 좌표 이동 (그림이 손가락을 따라오게 반대로)
        var crop = ImageTools.CropRect(_source.Size, _aspect, _view);
        var a = Area();
        double dx = (e.X - _last.X) * crop.Width / a.Width / _source.Width;
        double dy = (e.Y - _last.Y) * crop.Height / a.Height / _source.Height;
        _last = e.Location;
        Change(_view with { CenterX = _view.CenterX - dx, CenterY = _view.CenterY - dy });
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        if (_source == null) return;
        Change(_view with { Zoom = Math.Clamp(_view.Zoom * (e.Delta > 0 ? 1.1 : 1 / 1.1), 1, 4) });
    }

    /// <summary>중심을 실제로 보이는 영역 안으로 맞춰 저장 (가장자리에서 더 끌어도 밀리지 않게)</summary>
    void Change(CropView v)
    {
        if (_source == null) return;
        var r = ImageTools.CropRect(_source.Size, _aspect, v);
        _view = v with { CenterX = (r.X + r.Width / 2) / _source.Width, CenterY = (r.Y + r.Height / 2) / _source.Height };
        Rebuild();
        ViewChanged?.Invoke();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _preview?.Dispose();
        base.Dispose(disposing);
    }
}
