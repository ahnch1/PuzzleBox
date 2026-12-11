using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace PuzzleBox.Territory.Gui;

/// <summary>
/// 땅따먹기 판: 차지한 땅은 답안(없으면 원본), 빈 땅은 가림 그림(실루엣 또는 어둡게).
/// 선 · 플레이어 · 적, 새로 차지한 칸 번쩍임, 실패하면 붉게. 완성하면 전체 답안이 서서히 드러남
/// </summary>
public sealed class TerritoryView : Control
{
    static readonly Color TrailColor = Color.FromArgb(255, 214, 10);
    TerritoryGame? _game;
    Bitmap? _reveal, _cover, _revealScaled, _coverScaled;
    RectangleF _area;
    float _cw = 1, _ch = 1;

    public event Action<int>? CellPressed;
    public event Action<int>? CellDragged;
    public float Done { get; set; }
    public float ClaimFlash { get; set; }
    public float HitFlash { get; set; }
    public string? Banner { get; set; }

    public TerritoryView()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        BackColor = Color.FromArgb(30, 30, 40);
    }

    public void SetImages(Bitmap reveal, Bitmap cover) { _reveal = reveal; _cover = cover; Rescale(); }
    public void SetGame(TerritoryGame game) { _game = game; Rescale(); }

    void Rescale()
    {
        _revealScaled?.Dispose(); _coverScaled?.Dispose();
        _revealScaled = _coverScaled = null;
        if (_reveal == null || _cover == null || Width < 20 || Height < 20) { Invalidate(); return; }
        float scale = Math.Min((Width - 24f) / _reveal.Width, (Height - 24f) / _reveal.Height);
        var size = new Size(Math.Max(1, (int)(_reveal.Width * scale)), Math.Max(1, (int)(_reveal.Height * scale)));
        _area = new RectangleF((Width - size.Width) / 2, (Height - size.Height) / 2, size.Width, size.Height);
        _revealScaled = Scale(_reveal, size);
        _coverScaled = Scale(_cover, size);
        if (_game != null) { _cw = _area.Width / _game.Grid.Columns; _ch = _area.Height / _game.Grid.Rows; }
        Invalidate();
    }

    static Bitmap Scale(Bitmap src, Size size)
    {
        var b = new Bitmap(size.Width, size.Height, PixelFormat.Format32bppPArgb);
        using var g = Graphics.FromImage(b);
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.DrawImage(src, 0, 0, size.Width, size.Height);
        return b;
    }

    protected override void OnResize(EventArgs e) { base.OnResize(e); Rescale(); }

    RectangleF CellRect(int cell)
    {
        var (c, r) = _game!.Grid.CellOf(cell);
        return new RectangleF(_area.X + c * _cw, _area.Y + r * _ch, _cw, _ch);
    }

    PointF Center(int cell) { var r = CellRect(cell); return new PointF(r.X + _cw / 2, r.Y + _ch / 2); }

    public int CellAt(Point p)
    {
        if (_game == null) return -1;
        int c = (int)Math.Floor((p.X - _area.X) / _cw), r = (int)Math.Floor((p.Y - _area.Y) / _ch);
        return c < 0 || r < 0 || c >= _game.Grid.Columns || r >= _game.Grid.Rows ? -1 : _game.Grid.IndexOf(c, r);
    }

    /// <summary>값이 같은 칸들을 가로 줄 단위 사각형으로 묶은 경로</summary>
    GraphicsPath Cells(Func<int, bool> pick)
    {
        var path = new GraphicsPath();
        var grid = _game!.Grid;
        for (int r = 0; r < grid.Rows; r++)
            for (int c = 0; c < grid.Columns; c++)
            {
                if (!pick(grid.IndexOf(c, r))) continue;
                int start = c;
                while (c + 1 < grid.Columns && pick(grid.IndexOf(c + 1, r))) c++;
                path.AddRectangle(new RectangleF(_area.X + start * _cw, _area.Y + r * _ch, (c - start + 1) * _cw, _ch));
            }
        return path;
    }

    /// <summary>빈 땅과 나머지의 경계만 선으로</summary>
    void DrawEdges(Graphics g)
    {
        var grid = _game!.Grid;
        bool Free(int c, int r) => c >= 0 && r >= 0 && c < grid.Columns && r < grid.Rows && _game[grid.IndexOf(c, r)] == TerritoryGame.Free;
        using var edge = new Pen(Color.FromArgb(170, 255, 255, 255), 1.5f);
        for (int r = 0; r < grid.Rows; r++)
            for (int c = 0; c < grid.Columns; c++)
            {
                if (!Free(c, r)) continue;
                float x = _area.X + c * _cw, y = _area.Y + r * _ch;
                if (!Free(c - 1, r)) g.DrawLine(edge, x, y, x, y + _ch);
                if (!Free(c + 1, r)) g.DrawLine(edge, x + _cw, y, x + _cw, y + _ch);
                if (!Free(c, r - 1)) g.DrawLine(edge, x, y, x + _cw, y);
                if (!Free(c, r + 1)) g.DrawLine(edge, x, y + _ch, x + _cw, y + _ch);
            }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        if (_game == null || _revealScaled == null || _coverScaled == null) return;
        g.DrawImageUnscaled(_revealScaled, (int)_area.X, (int)_area.Y);
        using (var free = Cells(i => _game[i] == TerritoryGame.Free))
        {
            var state = g.Save();
            g.SetClip(free);
            g.DrawImageUnscaled(_coverScaled, (int)_area.X, (int)_area.Y);
            g.Restore(state);
            DrawEdges(g);
        }
        using (var walls = Cells(i => _game[i] == TerritoryGame.Wall))
        using (var hatch = new HatchBrush(HatchStyle.WideUpwardDiagonal, Color.FromArgb(90, 90, 100), Color.FromArgb(50, 50, 60)))
            g.FillPath(hatch, walls);
        if (ClaimFlash > 0 && _game.LastClaimed.Count > 0)
        {
            var set = _game.LastClaimed.ToHashSet();
            using var flash = Cells(set.Contains);
            using var b = new SolidBrush(Color.FromArgb((int)(150 * ClaimFlash), 255, 255, 255));
            g.FillPath(b, flash);
        }
        g.SmoothingMode = SmoothingMode.AntiAlias;
        float unit = Math.Min(_cw, _ch);
        if (_game.Trail.Count > 0)
        {
            using var pen = new Pen(TrailColor, Math.Max(2, unit * 0.45f)) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
            var pts = new[] { _game.TrailStart }.Concat(_game.Trail).Select(Center).ToArray();
            if (pts.Length > 1) g.DrawLines(pen, pts);
        }
        foreach (var en in _game.Enemies)
        {
            var r = CellRect(_game.Grid.IndexOf(en.X, en.Y));
            r.Inflate(unit * 0.12f, unit * 0.12f);
            if (en.Kind == EnemyKind.Bounce)
            {
                using var glow = new SolidBrush(Color.FromArgb(70, 231, 76, 60));
                g.FillEllipse(glow, RectangleF.Inflate(r, unit * 0.3f, unit * 0.3f));
                using var b = new SolidBrush(Color.FromArgb(231, 76, 60));
                g.FillEllipse(b, r);
            }
            else
            {
                using var b = new SolidBrush(Color.FromArgb(243, 156, 18));
                g.FillRectangle(b, r);
                using var p = new Pen(Color.FromArgb(120, 60, 0), Math.Max(1, unit * 0.12f));
                var c = new PointF(r.X + r.Width / 2, r.Y + r.Height / 2);
                if (en.Kind == EnemyKind.PatrolH) g.DrawLine(p, r.Left + 2, c.Y, r.Right - 2, c.Y);
                else g.DrawLine(p, c.X, r.Top + 2, c.X, r.Bottom - 2);
            }
        }
        if (Done <= 0)
        {
            var pr = CellRect(_game.Player);
            pr.Inflate(unit * 0.2f, unit * 0.2f);
            g.FillEllipse(Brushes.White, pr);
            using var ring = new Pen(Color.FromArgb(76, 175, 110), Math.Max(2, unit * 0.2f));
            g.DrawEllipse(ring, pr);
        }
        if (HitFlash > 0)
        {
            using var red = new SolidBrush(Color.FromArgb((int)(110 * HitFlash), 231, 76, 60));
            g.FillRectangle(red, _area);
        }
        if (Done > 0)
        {
            using var attr = new ImageAttributes();
            attr.SetColorMatrix(new ColorMatrix { Matrix33 = Done });
            g.DrawImage(_revealScaled, Rectangle.Round(_area), 0, 0, _revealScaled.Width, _revealScaled.Height, GraphicsUnit.Pixel, attr);
        }
        if (Banner != null)
        {
            using var f = new Font("Segoe UI", 18, FontStyle.Bold);
            var size = g.MeasureString(Banner, f);
            var box = new RectangleF((Width - size.Width) / 2 - 16, _area.Y + 16, size.Width + 32, size.Height + 12);
            using var bg = new SolidBrush(Color.FromArgb(200, 20, 20, 30));
            g.FillRectangle(bg, box);
            g.DrawString(Banner, f, Brushes.White, box.X + 16, box.Y + 6);
        }
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        Focus();
        if (e.Button == MouseButtons.Left && CellAt(e.Location) is int c and >= 0) CellPressed?.Invoke(c);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (e.Button == MouseButtons.Left && CellAt(e.Location) is int c and >= 0) CellDragged?.Invoke(c);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { _revealScaled?.Dispose(); _coverScaled?.Dispose(); }
        base.Dispose(disposing);
    }
}
