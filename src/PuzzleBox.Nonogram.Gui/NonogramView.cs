namespace PuzzleBox.Nonogram.Gui;

/// <summary>
/// 노노그램 판: 위 · 왼쪽 숫자 힌트 + 격자. 왼쪽 끌기: 칠하기(칠한 칸에서 시작하면 지우기),
/// 오른쪽 끌기: X 표시. 끌기는 처음 움직인 방향의 줄로 고정. 완성하면 격자 위로 답안이 드러남
/// </summary>
public sealed class NonogramView : Control
{
    static readonly Color Ink = Color.FromArgb(44, 62, 80);
    NonogramGame? _game;
    Bitmap? _final;
    float _cell = 20, _done;
    PointF _origin;                // 격자 왼쪽 위 (화면)
    int _hover = -1, _start = -1, _axis;   // _axis: 0 정함 전, 1 가로, 2 세로
    NonogramMark _paint;

    public event Action? StrokeEnded;

    public NonogramView()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        BackColor = Color.FromArgb(242, 242, 247);
    }

    public void SetGame(NonogramGame game, Bitmap final) { _game = game; _final = final; _done = 0; LayoutBoard(); Invalidate(); }

    /// <summary>완성 후 답안이 드러나는 정도 (0~1)</summary>
    public float Done { get => _done; set { _done = value; Invalidate(); } }

    const float RowStep = 0.85f, ColumnStep = 0.62f;   // 힌트 숫자 한 개 자리 (칸 크기 대비): 가로는 두 자리 숫자가 들어가게

    int LeftCount => _game == null ? 0 : Math.Max(1, _game.Clues.RowClues.Max(c => c.Length));
    int TopCount => _game == null ? 0 : Math.Max(1, _game.Clues.ColumnClues.Max(c => c.Length));

    void LayoutBoard()
    {
        if (_game == null || Width < 50 || Height < 50) return;
        float cols = _game.Grid.Columns + LeftCount * RowStep, rows = _game.Grid.Rows + TopCount * ColumnStep;
        _cell = Math.Max(6, Math.Min((Width - 24) / cols, (Height - 24) / rows));
        float w = cols * _cell, h = rows * _cell;
        _origin = new PointF((Width - w) / 2 + LeftCount * RowStep * _cell, (Height - h) / 2 + TopCount * ColumnStep * _cell);
    }

    protected override void OnResize(EventArgs e) { base.OnResize(e); LayoutBoard(); }

    RectangleF CellRect(int c, int r) => new(_origin.X + c * _cell, _origin.Y + r * _cell, _cell, _cell);

    int CellAt(Point p)
    {
        if (_game == null) return -1;
        int c = (int)Math.Floor((p.X - _origin.X) / _cell), r = (int)Math.Floor((p.Y - _origin.Y) / _cell);
        return c < 0 || r < 0 || c >= _game.Grid.Columns || r >= _game.Grid.Rows ? -1 : _game.Grid.IndexOf(c, r);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        if (_game == null) return;
        var grid = _game.Grid;
        var area = new RectangleF(_origin.X, _origin.Y, grid.Columns * _cell, grid.Rows * _cell);
        g.FillRectangle(Brushes.White, area);
        var (hc, hr) = _hover >= 0 ? grid.CellOf(_hover) : (-1, -1);
        using (var hl = new SolidBrush(Color.FromArgb(40, 52, 152, 219)))
        {
            if (hr >= 0) g.FillRectangle(hl, _origin.X - LeftCount * RowStep * _cell, _origin.Y + hr * _cell, area.Width + LeftCount * RowStep * _cell, _cell);
            if (hc >= 0) g.FillRectangle(hl, _origin.X + hc * _cell, _origin.Y - TopCount * ColumnStep * _cell, _cell, area.Height + TopCount * ColumnStep * _cell);
        }

        using var ink = new SolidBrush(Ink);
        using var cross = new Pen(Color.FromArgb(150, 127, 140, 141), Math.Max(1, _cell * 0.08f));
        for (int i = 0; i < grid.Count; i++)
        {
            var (c, r) = grid.CellOf(i);
            var rect = CellRect(c, r);
            if (_game[i] == NonogramMark.Filled) g.FillRectangle(ink, RectangleF.Inflate(rect, -0.5f, -0.5f));
            else if (_game[i] == NonogramMark.Cross)
            {
                float m = _cell * 0.28f;
                g.DrawLine(cross, rect.Left + m, rect.Top + m, rect.Right - m, rect.Bottom - m);
                g.DrawLine(cross, rect.Left + m, rect.Bottom - m, rect.Right - m, rect.Top + m);
            }
        }
        using (var thin = new Pen(Color.FromArgb(190, 195, 199)))
        using (var thick = new Pen(Color.FromArgb(90, 100, 110), 2))
        {
            for (int c = 0; c <= grid.Columns; c++) g.DrawLine(c % 5 == 0 || c == grid.Columns ? thick : thin, area.Left + c * _cell, area.Top, area.Left + c * _cell, area.Bottom);
            for (int r = 0; r <= grid.Rows; r++) g.DrawLine(r % 5 == 0 || r == grid.Rows ? thick : thin, area.Left, area.Top + r * _cell, area.Right, area.Top + r * _cell);
        }
        DrawClues(g);
        if (_done > 0 && _final != null)
        {
            using var attr = new System.Drawing.Imaging.ImageAttributes();
            attr.SetColorMatrix(new System.Drawing.Imaging.ColorMatrix { Matrix33 = _done });
            g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBilinear;
            g.DrawImage(_final, Rectangle.Round(area), 0, 0, _final.Width, _final.Height, GraphicsUnit.Pixel, attr);
        }
    }

    void DrawClues(Graphics g)
    {
        var grid = _game!.Grid;
        float rowStep = _cell * RowStep, colStep = _cell * ColumnStep;
        using var font = new Font("Segoe UI", Math.Max(6, _cell * 0.42f), FontStyle.Bold, GraphicsUnit.Pixel);
        using var center = new StringFormat(StringFormatFlags.NoWrap | StringFormatFlags.NoClip) { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        using var on = new SolidBrush(Ink);
        using var off = new SolidBrush(Color.FromArgb(180, 185, 190));
        for (int r = 0; r < grid.Rows; r++)
        {
            var clue = _game.Clues.RowClues[r];
            var brush = _game.RowDone(r) ? off : on;
            var nums = clue.Length == 0 ? new[] { 0 } : clue;
            for (int k = 0; k < nums.Length; k++)
                g.DrawString(nums[k].ToString(), font, brush, new RectangleF(_origin.X - (nums.Length - k) * rowStep - 2, _origin.Y + r * _cell, rowStep, _cell), center);
        }
        for (int c = 0; c < grid.Columns; c++)
        {
            var clue = _game.Clues.ColumnClues[c];
            var brush = _game.ColumnDone(c) ? off : on;
            var nums = clue.Length == 0 ? new[] { 0 } : clue;
            for (int k = 0; k < nums.Length; k++)
                g.DrawString(nums[k].ToString(), font, brush, new RectangleF(_origin.X + c * _cell, _origin.Y - (nums.Length - k) * colStep - 2, _cell, colStep), center);
        }
    }

    public bool Locked { get; set; }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        Focus();
        if (_game == null || Locked || e.Button == MouseButtons.Middle) return;   // 가운데: 화면 이동 (ZoomFrame)
        int cell = CellAt(e.Location);
        if (cell < 0) return;
        _paint = e.Button == MouseButtons.Right
            ? (_game[cell] == NonogramMark.Cross ? NonogramMark.None : NonogramMark.Cross)
            : (_game[cell] == NonogramMark.Filled ? NonogramMark.None : NonogramMark.Filled);
        _start = cell; _axis = 0;
        _game.BeginStroke();
        _game.Set(cell, _paint);
        Invalidate();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        int cell = CellAt(e.Location);
        if (cell != _hover) { _hover = cell; Invalidate(); }
        if (_start < 0 || cell < 0 || _game == null) return;
        var (sc, sr) = _game.Grid.CellOf(_start);
        var (c, r) = _game.Grid.CellOf(cell);
        if (_axis == 0 && (c != sc || r != sr)) _axis = Math.Abs(c - sc) >= Math.Abs(r - sr) ? 1 : 2;
        if (_axis == 1) r = sr; else if (_axis == 2) c = sc;
        // 시작 칸부터 지금 칸까지 줄을 따라 모두 (빠른 끌기)
        int dc = Math.Sign(c - sc), dr = Math.Sign(r - sr);
        for (int x = sc, y = sr; ; x += dc, y += dr)
        {
            _game.Set(_game.Grid.IndexOf(x, y), _paint);
            if (x == c && y == r) break;
        }
        Invalidate();
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (_start < 0 || _game == null) return;
        _start = -1;
        _game.EndStroke();
        StrokeEnded?.Invoke();
    }

    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hover = -1; Invalidate(); }
}
