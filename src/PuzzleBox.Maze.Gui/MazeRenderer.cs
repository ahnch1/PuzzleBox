using System.Drawing.Drawing2D;

namespace PuzzleBox.Maze.Gui;

/// <summary>
/// 미로 그리기 (이미지 좌표로 만든 도형을 화면 변환으로 그림 → 확대해도 선명).
/// 벽 · 미로 영역은 미로가 바뀔 때만, 공개 영역은 경로가 바뀔 때만 다시 만듦.
/// 벽은 화면 크기 그림으로 저장해 두고 확대 · 이동 · 크기가 바뀔 때만 다시 그림 (경로를 그릴 때 빠르게)
/// </summary>
public sealed class MazeRenderer : IDisposable
{
    readonly MazeGrid _grid;
    readonly float _cw, _ch;
    readonly GraphicsPath _walls = new();
    readonly Region _area = new();
    Region? _trail;
    int _trailVersion = -1;
    Bitmap? _wallCache;
    readonly PuzzleBox.Gui.Imaging.ScaledImageCache _answerCache = new();
    float[]? _wallKey;

    public MazeRenderer(MazeGrid grid, int imageWidth, int imageHeight)
    {
        _grid = grid;
        _cw = (float)imageWidth / grid.Columns;
        _ch = (float)imageHeight / grid.Rows;
        _area.MakeEmpty();
        for (int cell = 0; cell < grid.Columns * grid.Rows; cell++)
        {
            if (!grid.IsActive(cell)) continue;
            var r = CellRect(cell);
            _area.Union(r);
            // 동 · 남은 항상 이 칸이, 북 · 서는 이웃이 없을 때만 (중복 방지)
            if (!grid.IsOpen(cell, MazeGrid.E)) Line(r.Right, r.Top, r.Right, r.Bottom);
            if (!grid.IsOpen(cell, MazeGrid.S)) Line(r.Left, r.Bottom, r.Right, r.Bottom);
            if (!grid.IsActive(grid.Neighbor(cell, MazeGrid.N))) Line(r.Left, r.Top, r.Right, r.Top);
            if (!grid.IsActive(grid.Neighbor(cell, MazeGrid.W))) Line(r.Left, r.Top, r.Left, r.Bottom);
        }
    }

    void Line(float x1, float y1, float x2, float y2) { _walls.StartFigure(); _walls.AddLine(x1, y1, x2, y2); }

    public float CellWidth => _cw;
    public float CellHeight => _ch;

    public RectangleF CellRect(int cell) => new(cell % _grid.Columns * _cw, cell / _grid.Columns * _ch, _cw, _ch);
    public PointF Center(int cell) { var r = CellRect(cell); return new PointF(r.X + _cw / 2, r.Y + _ch / 2); }

    /// <summary>이미지 좌표 → 미로 칸 (밖이거나 미로가 아니면 -1)</summary>
    public int CellAt(PointF p)
    {
        int c = (int)Math.Floor(p.X / _cw), r = (int)Math.Floor(p.Y / _ch);
        if (c < 0 || r < 0 || c >= _grid.Columns || r >= _grid.Rows) return -1;
        int cell = r * _grid.Columns + c;
        return _grid.IsActive(cell) ? cell : -1;
    }

    /// <summary>
    /// 그리기. g.Transform은 이미지 → 화면. answer가 있으면 trail 칸(반경 radius)에 답안을 보여 줌,
    /// done(0~1): 완성 후 답안이 드러나는 정도
    /// </summary>
    public void Paint(Graphics g, Size screen, IReadOnlyList<int> path, int pathVersion, Bitmap? answer, int trailRadius, float done, Color accent)
    {
        var state = g.Save();
        int fade = (int)(255 * (1 - done));
        g.SmoothingMode = SmoothingMode.None;
        using (var tint = new SolidBrush(Color.FromArgb((int)(150 * (1 - done)), 18, 18, 32))) g.FillRegion(tint, _area);

        if (answer != null && trailRadius >= 0 && done < 1)
        {
            if (_trailVersion != pathVersion) { _trail?.Dispose(); _trail = BuildTrail(path, trailRadius); _trailVersion = pathVersion; }
            g.SetClip(_trail!, CombineMode.Replace);
            using (var m = g.Transform) PuzzleBox.Gui.Imaging.ScaledImageCache.DrawScreen(g, _answerCache.Get(answer, m, screen));
            g.ResetClip();
        }

        g.SmoothingMode = SmoothingMode.AntiAlias;
        float unit = Math.Min(_cw, _ch);
        if (fade > 0)
        {
            DrawWalls(g, screen, unit, fade);
            if (path.Count > 1)
            {
                using var line = new Pen(Color.FromArgb(fade * 230 / 255, accent), unit * 0.42f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
                g.DrawLines(line, path.Select(Center).ToArray());
            }
            Dot(g, _grid.Start, Color.FromArgb(fade, 46, 204, 113), unit * 0.36f);
            Dot(g, _grid.Goal, Color.FromArgb(fade, 231, 76, 60), unit * 0.36f);
            Dot(g, path[^1], Color.FromArgb(fade, 255, 255, 255), unit * 0.2f);
        }
        if (answer != null && done > 0)
        {
            using var attr = new System.Drawing.Imaging.ImageAttributes();
            attr.SetColorMatrix(new System.Drawing.Imaging.ColorMatrix { Matrix33 = done });
            var dest = new Rectangle(0, 0, (int)Math.Round(_cw * _grid.Columns), (int)Math.Round(_ch * _grid.Rows));
            g.SetClip(_area, CombineMode.Replace);
            g.InterpolationMode = InterpolationMode.Bilinear;
            g.DrawImage(answer, dest, 0, 0, answer.Width, answer.Height, GraphicsUnit.Pixel, attr);
        }
        g.Restore(state);
    }

    /// <summary>벽: 변환 · 화면 크기가 같으면 저장해 둔 그림을 그대로 (흐려질 때는 직접)</summary>
    void DrawWalls(Graphics g, Size screen, float unit, int alpha)
    {
        using var wall = new Pen(Color.FromArgb(alpha, 245, 245, 250), unit * 0.14f) { StartCap = LineCap.Square, EndCap = LineCap.Square };
        if (alpha < 255 || screen.Width <= 0 || screen.Height <= 0) { g.DrawPath(wall, _walls); return; }
        var m = g.Transform;
        var key = m.Elements.Append(screen.Width).Append(screen.Height).ToArray();
        if (_wallCache == null || _wallKey == null || !key.SequenceEqual(_wallKey))
        {
            _wallCache?.Dispose();
            _wallCache = new Bitmap(screen.Width, screen.Height, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
            using var cg = Graphics.FromImage(_wallCache);
            cg.SmoothingMode = SmoothingMode.AntiAlias;
            cg.Transform = m;
            cg.DrawPath(wall, _walls);
            _wallKey = key;
        }
        var state = g.Save();
        g.ResetTransform();
        g.ResetClip();
        g.CompositingQuality = CompositingQuality.HighSpeed;
        g.DrawImageUnscaled(_wallCache, 0, 0);
        g.Restore(state);
        m.Dispose();
    }

    void Dot(Graphics g, int cell, Color color, float radius)
    {
        var c = Center(cell);
        using var b = new SolidBrush(color);
        g.FillEllipse(b, c.X - radius, c.Y - radius, radius * 2, radius * 2);
    }

    Region BuildTrail(IReadOnlyList<int> path, int radius)
    {
        var cells = new HashSet<int>();
        foreach (int cell in path)
        {
            int x = cell % _grid.Columns, y = cell / _grid.Columns;
            for (int dy = -radius; dy <= radius; dy++)
                for (int dx = -radius; dx <= radius; dx++)
                {
                    int nx = x + dx, ny = y + dy;
                    if (nx < 0 || ny < 0 || nx >= _grid.Columns || ny >= _grid.Rows) continue;
                    int n = ny * _grid.Columns + nx;
                    if (_grid.IsActive(n)) cells.Add(n);
                }
        }
        var region = new Region();
        region.MakeEmpty();
        foreach (int c in cells) region.Union(CellRect(c));
        return region;
    }

    public void Dispose() { _walls.Dispose(); _area.Dispose(); _trail?.Dispose(); _wallCache?.Dispose(); _answerCache.Dispose(); }
}
