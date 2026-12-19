using System.Drawing.Drawing2D;
using PuzzleBox.Gui.Play;

namespace PuzzleBox.Jigsaw.Gui;

/// <summary>
/// 직소 탁자: 가운데 판(실루엣 안내) + 흩어진 조각. 왼쪽 끌기: 조각(묶음) 이동, 빈 곳 · 오른쪽 끌기: 화면 이동, 휠: 확대
/// </summary>
public sealed class JigsawView : Control, IZoomView
{
    JigsawGame? _game;
    JigsawPieces? _pieces;
    Bitmap? _guide, _final;
    float _scale = 1, _fit = 1, _zoom = 1;
    PointF _offset;
    int _dragPiece = -1;
    bool _panning;
    Point _last;
    PointF _lastTable;

    public event Action? PieceDropped;
    public bool Completed { get; set; }
    public event Action? ZoomChanged;
    public double Zoom => _zoom;
    public double MaxZoom => 6;
    /// <summary>비율 고정: 휠로 확대하지 않음</summary>
    public bool ZoomLocked { get; set; }

    public JigsawView()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        BackColor = Color.FromArgb(46, 52, 64);
    }

    /// <summary>guide: 판의 안내 그림(실루엣), final: 완성 후 판에 보일 그림(답안 또는 원본)</summary>
    public void SetGame(JigsawGame game, JigsawPieces pieces, Bitmap guide, Bitmap final)
    {
        _game = game; _pieces = pieces; _guide = guide; _final = final;
        ResetView();
    }

    public void ResetView()
    {
        if (_game == null || Width <= 0 || Height <= 0) return;
        _zoom = 1;
        _fit = (float)Math.Min(Width / _game.TableWidth, Height / _game.TableHeight);
        _scale = _fit;
        _offset = new PointF((float)(Width - _game.TableWidth * _scale) / 2, (float)(Height - _game.TableHeight * _scale) / 2);
        Invalidate();
        ZoomChanged?.Invoke();
    }

    protected override void OnResize(EventArgs e) { base.OnResize(e); ResetView(); }

    PointF ToTable(Point p) => new((p.X - _offset.X) / _scale, (p.Y - _offset.Y) / _scale);

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        if (_game == null || _pieces == null) return;
        g.TranslateTransform(_offset.X, _offset.Y);
        g.ScaleTransform(_scale, _scale);
        g.InterpolationMode = _scale < _pieces.RenderScale ? InterpolationMode.Bilinear : InterpolationMode.HighQualityBilinear;
        g.PixelOffsetMode = PixelOffsetMode.Half;

        var board = new RectangleF((float)_game.BoardX, (float)_game.BoardY, (float)(_game.Cut.CellWidth * _game.Grid.Columns), (float)(_game.Cut.CellHeight * _game.Grid.Rows));
        using (var b = new SolidBrush(Color.FromArgb(36, 40, 50))) g.FillRectangle(b, board);
        if (_guide != null)
        {
            using var attr = new System.Drawing.Imaging.ImageAttributes();
            attr.SetColorMatrix(new System.Drawing.Imaging.ColorMatrix { Matrix33 = Completed ? 0f : 0.35f });
            g.DrawImage(_guide, Rectangle.Round(board), 0, 0, _guide.Width, _guide.Height, GraphicsUnit.Pixel, attr);
        }
        using (var frame = new Pen(Color.FromArgb(120, 255, 255, 255), 2 / _scale)) g.DrawRectangle(frame, board.X, board.Y, board.Width, board.Height);

        float m = (float)_pieces.Margin, s = _pieces.RenderScale;
        foreach (bool lockedPass in new[] { true, false })
            foreach (int i in _game.ZOrder)
            {
                if (_game.IsLocked(i) != lockedPass) continue;
                var (x, y) = _game.Position(i);
                var face = _pieces.Face(i, lockedPass);
                g.DrawImage(face, (float)x - m, (float)y - m, face.Width / s, face.Height / s);
            }
        if (Completed && _final != null) g.DrawImage(_final, board);   // 완성: 조각 선 없이 그림 전체
    }

    int PieceAt(PointF t)
    {
        if (_game == null || _pieces == null) return -1;
        for (int k = _game.ZOrder.Count - 1; k >= 0; k--)
        {
            int i = _game.ZOrder[k];
            if (_game.IsLocked(i)) continue;
            var (x, y) = _game.Position(i);
            if (_pieces.Contains(i, t.X - x, t.Y - y)) return i;
        }
        return -1;
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        Focus();
        _last = e.Location;
        _lastTable = ToTable(e.Location);
        if (e.Button == MouseButtons.Left && !Completed && _game != null)
        {
            int p = PieceAt(_lastTable);
            if (p >= 0 && _game.BeginMove(p)) { _dragPiece = p; Invalidate(); return; }
        }
        _panning = true;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (_dragPiece >= 0 && _game != null)
        {
            var t = ToTable(e.Location);
            _game.MoveGroup(_dragPiece, t.X - _lastTable.X, t.Y - _lastTable.Y);
            _lastTable = t;
            Invalidate();
        }
        else if (_panning)
        {
            _offset = new PointF(_offset.X + e.X - _last.X, _offset.Y + e.Y - _last.Y);
            _last = e.Location;
            Clamp();
            Invalidate();
        }
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (_dragPiece >= 0 && _game != null)
        {
            // 빠르게 놓으면 마지막 움직임이 안 왔을 수 있음: 놓은 자리까지 옮긴 뒤 판정
            var t = ToTable(e.Location);
            _game.MoveGroup(_dragPiece, t.X - _lastTable.X, t.Y - _lastTable.Y);
            _game.Drop(_dragPiece);
            _dragPiece = -1;
            Invalidate();
            PieceDropped?.Invoke();
        }
        _panning = false;
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        if (_game == null || ZoomLocked) return;
        ZoomAt(_zoom * (e.Delta > 0 ? 1.2 : 1 / 1.2), e.Location);
    }

    public void ZoomAt(double zoom, Point? anchor)
    {
        if (_game == null) return;
        var at = anchor ?? new Point(Width / 2, Height / 2);
        var before = ToTable(at);
        _zoom = (float)Math.Clamp(zoom, 1, MaxZoom);
        _scale = _fit * _zoom;
        _offset = new PointF(at.X - before.X * _scale, at.Y - before.Y * _scale);
        Clamp();
        Invalidate();
        ZoomChanged?.Invoke();
    }

    /// <summary>탁자가 화면 밖으로 다 나가지 않게 (작으면 가운데)</summary>
    void Clamp()
    {
        if (_game == null) return;
        float w = (float)_game.TableWidth * _scale, h = (float)_game.TableHeight * _scale;
        float x = w <= Width ? (Width - w) / 2 : Math.Clamp(_offset.X, Width - w, 0);
        float y = h <= Height ? (Height - h) / 2 : Math.Clamp(_offset.Y, Height - h, 0);
        _offset = new PointF(x, y);
    }
}
