using System.Drawing.Drawing2D;
using PuzzleBox.Core.Grid;
using PuzzleBox.Gui.Imaging;

namespace PuzzleBox.Gui.Board;

/// <summary>
/// 격자 타일 판 (회전 · 슬라이딩 공용, 이후 지뢰찾기 등에서도 사용).
///   자리마다 TileAt(자리) → (타일 번호, 시계 방향 90° 횟수)를 그 자리에 그림
///   탭(클릭) → CellClicked, 끌어서 다른 칸에 놓기 → CellDragged
///   보기: 제자리 표시, 반투명 가이드, 원본 보기, 자리별 답안 공개, 완성
///   답안 공개 · 완성은 실루엣에서 답안으로 서서히 번짐 (기획서 4.3)
///   타일 테두리는 살짝 돋아 보이게 (Emboss, 완성하면 평평한 그림 전체)
/// 그리기 속도를 위해 화면 크기로 줄인 이미지를 캐시해 1:1로 잘라 그린다.
/// </summary>
public sealed class TileBoardView : Control
{
    Bitmap? _image, _answer;          // 원본 크기 (소유하지 않음)
    Bitmap? _scaled, _scaledAnswer;   // 화면 크기 캐시
    Rectangle _area;                  // 판이 그려지는 영역
    GridSize _grid = new(1, 1);
    int _down = -1, _hover = -1;
    Point _downPt, _dragPt;
    bool _dragging;
    float[]? _alpha;                  // 자리별 답안 공개 정도 (0~1, 애니메이션)
    float _completeAlpha;
    readonly System.Windows.Forms.Timer _anim = new() { Interval = 30 };
    const float FadeStep = 0.07f;

    public Func<int, (int Tile, int Turn)> TileAt { get; set; } = p => (p, 0);
    public Func<int, bool> IsCorrect { get; set; } = _ => false;
    /// <summary>비워 둘 자리 (슬라이딩 빈칸)</summary>
    public Func<int, bool> IsHidden { get; set; } = _ => false;
    /// <summary>답안 이미지를 보여 줄 자리 (자리 기준, 기획서 4.3)</summary>
    public Func<int, bool> RevealAnswer { get; set; } = _ => false;

    public bool ShowCorrect { get => _showCorrect; set { _showCorrect = value; Invalidate(); } }
    public bool ShowGuide { get => _showGuide; set { _showGuide = value; Invalidate(); } }
    public bool ShowOriginal { get => _showOriginal; set { _showOriginal = value; Invalidate(); } }
    /// <summary>완성: 격자 없이 전체 그림 (답안이 있으면 답안)</summary>
    public bool Completed { get => _completed; set { _completed = value; Invalidate(); } }
    /// <summary>끌기 허용 (회전 퍼즐 교환)</summary>
    public bool AllowDrag { get; set; } = true;
    bool _showCorrect, _showGuide, _showOriginal, _completed;

    public event Action<int, MouseButtons>? CellClicked;
    public event Action<int, int>? CellDragged;

    public TileBoardView()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        BackColor = Theme.Surface;
        Dock = DockStyle.Fill;
        _anim.Tick += (_, _) => Animate();
    }

    public GridSize Grid { get => _grid; set { _grid = value; _alpha = null; Invalidate(); } }

    /// <summary>표시할 이미지 (원본 · 답안). 소유권은 호출한 쪽</summary>
    public void SetImages(Bitmap? image, Bitmap? answer)
    {
        _image = image; _answer = answer;
        _completed = false;
        _completeAlpha = 0;
        _alpha = null;
        RebuildCache();
    }

    protected override void OnResize(EventArgs e) { base.OnResize(e); RebuildCache(); }

    void RebuildCache()
    {
        _scaled?.Dispose(); _scaledAnswer?.Dispose();
        _scaled = _scaledAnswer = null;
        if (_image == null || Width < 20 || Height < 20) { Invalidate(); return; }
        const int Margin = 16;
        double s = Math.Min((Width - 2.0 * Margin) / _image.Width, (Height - 2.0 * Margin) / _image.Height);
        int w = Math.Max(1, (int)(_image.Width * s)), h = Math.Max(1, (int)(_image.Height * s));
        _area = new Rectangle((Width - w) / 2, (Height - h) / 2, w, h);
        _scaled = ImageTools.Scale(_image, w, h);
        if (_answer != null) _scaledAnswer = ImageTools.Scale(_answer, w, h);
        Invalidate();
    }

    Rectangle CellRect(int index)
    {
        var (x, y, w, h) = _grid.CellRect(index, _area.Width, _area.Height);
        return new Rectangle(_area.X + x, _area.Y + y, w, h);
    }

    Rectangle SourceRect(int index)
    {
        var (x, y, w, h) = _grid.CellRect(index, _area.Width, _area.Height);
        return new Rectangle(x, y, w, h);
    }

    public int HitTest(Point p)
    {
        if (_scaled == null || !_area.Contains(p)) return -1;
        int c = Math.Min(_grid.Columns - 1, (p.X - _area.X) * _grid.Columns / _area.Width);
        int r = Math.Min(_grid.Rows - 1, (p.Y - _area.Y) * _grid.Rows / _area.Height);
        return _grid.IndexOf(c, r);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        if (_scaled == null) return;
        g.InterpolationMode = InterpolationMode.NearestNeighbor;
        g.PixelOffsetMode = PixelOffsetMode.Half;

        if (_showOriginal && !_completed) { g.DrawImageUnscaled(_scaled, _area.Location); return; }
        var full = _scaledAnswer ?? _scaled;
        if (_completeAlpha >= 1) { g.DrawImageUnscaled(full, _area.Location); return; }
        EnsureAlpha();

        using (var empty = new SolidBrush(Color.FromArgb(40, 40, 52))) g.FillRectangle(empty, _area);
        for (int pos = 0; pos < _grid.Count; pos++)
        {
            if (IsHidden(pos) || (_dragging && pos == _down)) continue;
            DrawCell(g, pos, CellRect(pos));
        }

        if (_showGuide)
        {
            using var ia = new System.Drawing.Imaging.ImageAttributes();
            ia.SetColorMatrix(new System.Drawing.Imaging.ColorMatrix { Matrix33 = 0.35f });
            g.DrawImage(_scaled, _area, 0, 0, _scaled.Width, _scaled.Height, GraphicsUnit.Pixel, ia);
        }

        using (var line = new Pen(Color.FromArgb(90, 0, 0, 0)))
            for (int pos = 0; pos < _grid.Count; pos++) g.DrawRectangle(line, CellRect(pos));

        if (_showCorrect)
            using (var ok = new SolidBrush(Color.FromArgb(220, 46, 204, 113)))
                for (int pos = 0; pos < _grid.Count; pos++)
                {
                    if (IsHidden(pos) || !IsCorrect(pos)) continue;
                    var r = CellRect(pos);
                    int m = Math.Clamp(Math.Min(r.Width, r.Height) / 6, 6, 18);
                    g.FillPolygon(ok, new[] { new Point(r.Right - m, r.Y), new Point(r.Right, r.Y), new Point(r.Right, r.Y + m) });
                }

        if (_dragging && _down >= 0)
        {
            if (_hover >= 0 && _hover != _down)
                using (var hi = new Pen(Color.FromArgb(255, 241, 196, 15), 3)) g.DrawRectangle(hi, CellRect(_hover));
            var r = CellRect(_down);
            r.Offset(_dragPt.X - _downPt.X, _dragPt.Y - _downPt.Y);
            DrawCell(g, _down, r);
            using var border = new Pen(Color.White, 2);
            g.DrawRectangle(border, r);
        }

        if (_completeAlpha > 0) DrawFaded(g, full, _area, new Rectangle(Point.Empty, full.Size), _completeAlpha);
    }

    /// <summary>복원한 상태는 애니메이션 없이 바로</summary>
    void EnsureAlpha()
    {
        if (_alpha != null && _alpha.Length == _grid.Count) return;
        _alpha = new float[_grid.Count];
        for (int i = 0; i < _alpha.Length; i++) _alpha[i] = RevealAnswer(i) ? 1 : 0;
        _completeAlpha = _completed ? 1 : 0;
    }

    protected override void OnInvalidated(InvalidateEventArgs e)
    {
        base.OnInvalidated(e);
        if (!_anim.Enabled && !DesignMode) _anim.Start();
    }

    /// <summary>공개 정도를 목표(공개 여부)로 한 단계씩. 다 맞으면 멈춤</summary>
    void Animate()
    {
        if (_scaled == null || _alpha == null || _alpha.Length != _grid.Count) { _anim.Stop(); return; }
        bool changed = false;
        for (int i = 0; i < _alpha.Length; i++) changed |= Step(ref _alpha[i], RevealAnswer(i) ? 1 : 0);
        changed |= Step(ref _completeAlpha, _completed ? 1 : 0);
        if (changed) base.Invalidate(); else _anim.Stop();
    }

    static bool Step(ref float v, float target)
    {
        if (v == target) return false;
        v = v < target ? Math.Min(target, v + FadeStep) : Math.Max(target, v - FadeStep);
        return true;
    }

    static void DrawFaded(Graphics g, Image img, Rectangle dest, Rectangle src, float alpha)
    {
        using var ia = new System.Drawing.Imaging.ImageAttributes();
        ia.SetColorMatrix(new System.Drawing.Imaging.ColorMatrix { Matrix33 = alpha });
        g.DrawImage(img, dest, src.X, src.Y, src.Width, src.Height, GraphicsUnit.Pixel, ia);
    }

    /// <summary>자리 pos의 타일을 dest에 (회전 적용). 답안 공개 자리는 그 자리의 답안</summary>
    void DrawCell(Graphics g, int pos, Rectangle dest)
    {
        float a = _scaledAnswer != null && _alpha != null && pos < _alpha.Length ? _alpha[pos] : 0;
        if (a < 1) DrawTile(g, pos, dest);
        if (a > 0) DrawFaded(g, _scaledAnswer!, dest, SourceRect(pos), a);   // 답안은 자리 기준
        Emboss.DrawRect(g, dest);   // 테두리가 살짝 돋아 보이게
    }

    void DrawTile(Graphics g, int pos, Rectangle dest)
    {
        var (tile, turn) = TileAt(pos);
        var src = SourceRect(tile);
        if (turn == 0) { g.DrawImage(_scaled!, dest, src, GraphicsUnit.Pixel); return; }
        var state = g.Save();
        g.TranslateTransform(dest.X + dest.Width / 2f, dest.Y + dest.Height / 2f);
        g.RotateTransform(90 * turn);
        bool odd = turn % 2 == 1;
        float w = odd ? dest.Height : dest.Width, h = odd ? dest.Width : dest.Height;
        g.DrawImage(_scaled!, new RectangleF(-w / 2, -h / 2, w, h), src, GraphicsUnit.Pixel);
        g.Restore(state);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        Focus();
        if (_completed || e.Button == MouseButtons.Middle) return;   // 가운데: 화면 이동 (ZoomFrame)
        _down = HitTest(e.Location);
        _downPt = _dragPt = e.Location;
        _dragging = false;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (_down < 0 || e.Button == MouseButtons.None) return;
        if (!_dragging && AllowDrag && e.Button == MouseButtons.Left && !IsHidden(_down)
            && (Math.Abs(e.X - _downPt.X) > 6 || Math.Abs(e.Y - _downPt.Y) > 6)) _dragging = true;
        if (_dragging) { _dragPt = e.Location; _hover = HitTest(e.Location); Invalidate(); }
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        int down = _down;
        _down = -1;
        if (down < 0) return;
        if (_dragging)
        {
            _dragging = false;
            int target = HitTest(e.Location);
            Invalidate();
            if (target >= 0 && target != down) CellDragged?.Invoke(down, target);
            return;
        }
        if (HitTest(e.Location) == down) CellClicked?.Invoke(down, e.Button);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { _anim.Dispose(); _scaled?.Dispose(); _scaledAnswer?.Dispose(); }
        base.Dispose(disposing);
    }
}
