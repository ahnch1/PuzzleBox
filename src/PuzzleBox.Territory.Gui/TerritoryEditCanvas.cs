using PuzzleBox.Core.Grid;

namespace PuzzleBox.Territory.Gui;

/// <summary>에디터 판: 왼쪽 끌기 = 장애물 칠하기/지우기, 오른쪽 클릭 = 적 놓기 (없음 → 튕김 → 가로 → 세로 → 없음)</summary>
public sealed class TerritoryEditCanvas : Control
{
    GridSize _grid = new(40, 40);
    bool[] _walls = new bool[1600];
    List<TerritoryEnemy> _enemies = new();
    Bitmap? _image;
    bool? _paint;

    public event Action? Edited;
    public bool[] Walls => _walls;
    public List<TerritoryEnemy> Enemies => _enemies;

    public TerritoryEditCanvas()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        Size = new Size(250, 250);
        Cursor = Cursors.Cross;
    }

    public void SetImage(Bitmap? image) { _image?.Dispose(); _image = image; Invalidate(); }

    public void Set(GridSize grid, bool[] walls, List<TerritoryEnemy> enemies)
    {
        _grid = grid; _walls = walls; _enemies = enemies;
        Height = (int)Math.Round(Width * (double)grid.Rows / grid.Columns);
        Invalidate();
    }

    float Cw => (float)Width / _grid.Columns;
    float Ch => (float)Height / _grid.Rows;

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Color.FromArgb(40, 40, 50));
        if (_image != null) g.DrawImage(_image, 0, 0, Width, Height);
        using (var dim = new SolidBrush(Color.FromArgb(90, 0, 0, 0))) g.FillRectangle(dim, ClientRectangle);
        using var border = new SolidBrush(Color.FromArgb(120, 76, 175, 110));
        using var wall = new SolidBrush(Color.FromArgb(220, 70, 70, 85));
        for (int i = 0; i < _grid.Count; i++)
        {
            var (c, r) = _grid.CellOf(i);
            if (TerritoryGame.IsBorder(_grid, i)) g.FillRectangle(border, c * Cw, r * Ch, Cw, Ch);
            else if (_walls[i]) g.FillRectangle(wall, c * Cw, r * Ch, Cw, Ch);
        }
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        foreach (var en in _enemies)
        {
            var rect = new RectangleF(en.X * Cw - 2, en.Y * Ch - 2, Cw + 4, Ch + 4);
            using var b = new SolidBrush(en.Kind == EnemyKind.Bounce ? Color.FromArgb(231, 76, 60) : Color.FromArgb(243, 156, 18));
            if (en.Kind == EnemyKind.Bounce) g.FillEllipse(b, rect); else g.FillRectangle(b, rect);
        }
        var (pc, pr) = (_grid.Columns / 2, _grid.Rows - 1);
        g.FillEllipse(Brushes.White, pc * Cw - 2, pr * Ch - 2, Cw + 4, Ch + 4);
    }

    int CellAt(Point p)
    {
        int c = (int)(p.X / Cw), r = (int)(p.Y / Ch);
        if (c < 1 || r < 1 || c >= _grid.Columns - 1 || r >= _grid.Rows - 1) return -1;   // 테두리 제외
        return _grid.IndexOf(c, r);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        int i = CellAt(e.Location);
        if (i < 0) return;
        if (e.Button == MouseButtons.Right) { CycleEnemy(i); return; }
        _paint = !_walls[i];
        PaintWall(i);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (_paint != null) PaintWall(CellAt(e.Location));
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (_paint == null) return;
        _paint = null;
        Edited?.Invoke();
    }

    void PaintWall(int i)
    {
        if (i < 0 || _walls[i] == _paint) return;
        _walls[i] = _paint!.Value;
        if (_walls[i]) _enemies.RemoveAll(en => _grid.IndexOf(en.X, en.Y) == i);
        Invalidate();
    }

    void CycleEnemy(int i)
    {
        var (c, r) = _grid.CellOf(i);
        int k = _enemies.FindIndex(en => en.X == c && en.Y == r);
        if (k < 0) { _walls[i] = false; _enemies.Add(new TerritoryEnemy(c, r, EnemyKind.Bounce, 1, -1)); }
        else if (_enemies[k].Kind == EnemyKind.PatrolV) _enemies.RemoveAt(k);
        else _enemies[k] = _enemies[k] with { Kind = _enemies[k].Kind + 1 };
        Invalidate();
        Edited?.Invoke();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _image?.Dispose();
        base.Dispose(disposing);
    }
}
