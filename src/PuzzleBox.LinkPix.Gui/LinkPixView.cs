using System.Drawing.Drawing2D;
using PuzzleBox.Gui.Imaging;

namespace PuzzleBox.LinkPix.Gui;

/// <summary>
/// Link-a-Pix 판: 숫자 칸(색 숫자)에서 끌어 경로를 그림, 되돌아가면 지워짐, 맞는 끝에서 놓으면 연결.
/// 1은 누르기만. 이어진 칸을 누르면 그 연결을 지움. 빈 배경 칸(블럭 아님)은 비워 두고 지나갈 수 없음.
/// 정답 경로와 같은 연결은 그 칸들을 원래 그림(답안, 없으면 원본)으로 보여 줌.
/// 완성하면 픽셀 그림 → 답안 이미지 (빈 칸 자리까지 그림 전체가 서서히 나타남)
/// </summary>
public sealed class LinkPixView : Control
{
    LinkPixGame? _game;
    Color[] _palette = [];
    Bitmap? _final;
    Bitmap? _photo;   // _final을 판 크기로 줄인 것 (맞은 연결 칸에 잘라 그림)
    float _cell = 20, _done;
    PointF _origin;
    readonly List<int> _stroke = new();
    int _down = -1;

    public event Action? Changed;
    public bool Locked { get; set; }
    public float Done { get => _done; set { _done = value; Invalidate(); } }

    public LinkPixView()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        BackColor = Color.FromArgb(242, 242, 247);
    }

    public void SetGame(LinkPixGame game, Color[] palette, Bitmap final)
    {
        _game = game; _palette = palette; _final = final; _done = 0;
        _stroke.Clear();
        LayoutBoard();
        Invalidate();
    }

    void LayoutBoard()
    {
        if (_game == null) return;
        var g = _game.Puzzle.Grid;
        _cell = Math.Max(8, Math.Min((Width - 24f) / g.Columns, (Height - 24f) / g.Rows));
        _origin = new PointF((Width - _cell * g.Columns) / 2, (Height - _cell * g.Rows) / 2);
        _photo?.Dispose();
        _photo = null;   // 다음 그리기 때 판 크기로 다시
    }

    Bitmap? Photo(RectangleF area)
    {
        if (_final == null || area.Width < 1 || area.Height < 1) return null;
        int w = (int)Math.Ceiling(area.Width), h = (int)Math.Ceiling(area.Height);
        if (_photo == null || _photo.Width != w || _photo.Height != h) { _photo?.Dispose(); _photo = ImageTools.Scale(_final, w, h); }
        return _photo;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _photo?.Dispose();
        base.Dispose(disposing);
    }

    protected override void OnResize(EventArgs e) { base.OnResize(e); LayoutBoard(); }

    RectangleF CellRect(int cell)
    {
        var (c, r) = _game!.Puzzle.Grid.CellOf(cell);
        return new RectangleF(_origin.X + c * _cell, _origin.Y + r * _cell, _cell, _cell);
    }

    PointF Center(int cell) { var r = CellRect(cell); return new PointF(r.X + _cell / 2, r.Y + _cell / 2); }

    int CellAt(Point p)
    {
        if (_game == null) return -1;
        var grid = _game.Puzzle.Grid;
        int c = (int)Math.Floor((p.X - _origin.X) / _cell), r = (int)Math.Floor((p.Y - _origin.Y) / _cell);
        return c < 0 || r < 0 || c >= grid.Columns || r >= grid.Rows ? -1 : grid.IndexOf(c, r);
    }

    static Color Ink(Color background) => 0.299 * background.R + 0.587 * background.G + 0.114 * background.B > 150 ? Color.FromArgb(44, 62, 80) : Color.White;

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        if (_game == null) return;
        var grid = _game.Puzzle.Grid;
        var area = new RectangleF(_origin.X, _origin.Y, grid.Columns * _cell, grid.Rows * _cell);
        DrawBoard(g, area);
        var correct = _game.Links.Select(l => _game.IsCorrect(l)).ToArray();
        for (int i = 0; i < _game.Links.Count; i++)
        {
            if (correct[i]) continue;
            var link = _game.Links[i];
            using var fill = new SolidBrush(_palette[_game.Puzzle.Colors[link[0]]]);
            foreach (int c in link) g.FillRectangle(fill, CellRect(c));
        }
        DrawGridLines(g, area);
        DrawCorrect(g, area, correct);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        for (int i = 0; i < _game.Links.Count; i++)
            if (!correct[i]) DrawPath(g, _game.Links[i], Color.FromArgb(90, Ink(_palette[_game.Puzzle.Colors[_game.Links[i][0]]])), _cell * 0.14f);
        if (_stroke.Count > 0)
        {
            var color = _palette[_game.Puzzle.Clues[_stroke[0]].Color];
            using (var hl = new SolidBrush(Color.FromArgb(110, color))) foreach (int c in _stroke) g.FillRectangle(hl, CellRect(c));
            DrawPath(g, _stroke, Color.FromArgb(200, Color.FromArgb(44, 62, 80)), _cell * 0.18f);
        }
        DrawClues(g);
        if (_stroke.Count > 0)
        {
            var clue = _game.Puzzle.Clues[_stroke[0]];
            var p = Center(_stroke[^1]);
            string text = $"{_stroke.Count}/{clue.Number}";
            using var f = new Font("Segoe UI", Math.Max(9, _cell * 0.4f), FontStyle.Bold, GraphicsUnit.Pixel);
            var size = g.MeasureString(text, f);
            var box = new RectangleF(p.X + _cell * 0.4f, p.Y - _cell * 0.9f, size.Width + 6, size.Height);
            g.FillRectangle(Brushes.Black, box);
            g.DrawString(text, f, Brushes.White, box.X + 3, box.Y);
        }
        if (_done > 0 && _final != null)
        {
            using var attr = new System.Drawing.Imaging.ImageAttributes();
            attr.SetColorMatrix(new System.Drawing.Imaging.ColorMatrix { Matrix33 = _done });
            g.InterpolationMode = InterpolationMode.HighQualityBilinear;
            g.DrawImage(_final, Rectangle.Round(area), 0, 0, _final.Width, _final.Height, GraphicsUnit.Pixel, attr);
        }
    }

    /// <summary>맞은 연결: 그 칸들에 원래 그림 (칸 선 없이)</summary>
    void DrawCorrect(Graphics g, RectangleF area, bool[] correct)
    {
        if (!correct.Contains(true) || Photo(area) is not { } photo) return;
        using var cells = new GraphicsPath(FillMode.Winding);
        for (int i = 0; i < correct.Length; i++)
            if (correct[i]) foreach (int c in _game!.Links[i]) cells.AddRectangle(CellRect(c));
        var state = g.Save();
        g.SetClip(cells);
        g.DrawImageUnscaled(photo, (int)Math.Floor(area.X), (int)Math.Floor(area.Y));
        g.Restore(state);
    }

    /// <summary>판 바탕: 블럭 칸은 흰색, 빈 배경 칸(블럭 아님)은 둘레와 같은 색으로 비워 둠</summary>
    void DrawBoard(Graphics g, RectangleF area)
    {
        var puzzle = _game!.Puzzle;
        if (puzzle.BlockCount == puzzle.Grid.Count) { g.FillRectangle(Brushes.White, area); return; }
        for (int i = 0; i < puzzle.Grid.Count; i++)
            if (!puzzle.IsEmpty(i)) g.FillRectangle(Brushes.White, CellRect(i));
    }

    /// <summary>칸 선: 모든 칸이 블럭이면 판 전체, 아니면 블럭 칸 둘레만</summary>
    void DrawGridLines(Graphics g, RectangleF area)
    {
        var puzzle = _game!.Puzzle;
        var grid = puzzle.Grid;
        using var line = new Pen(Color.FromArgb(215, 218, 222));
        if (puzzle.BlockCount == grid.Count)
        {
            for (int c = 0; c <= grid.Columns; c++) g.DrawLine(line, area.Left + c * _cell, area.Top, area.Left + c * _cell, area.Bottom);
            for (int r = 0; r <= grid.Rows; r++) g.DrawLine(line, area.Left, area.Top + r * _cell, area.Right, area.Top + r * _cell);
            return;
        }
        for (int i = 0; i < grid.Count; i++)
            if (!puzzle.IsEmpty(i)) { var r = CellRect(i); g.DrawRectangle(line, r.X, r.Y, r.Width, r.Height); }
    }

    void DrawPath(Graphics g, IReadOnlyList<int> path, Color color, float width)
    {
        if (path.Count < 2) return;
        using var pen = new Pen(color, width) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
        g.DrawLines(pen, path.Select(Center).ToArray());
    }

    void DrawClues(Graphics g)
    {
        using var font = new Font("Segoe UI", Math.Max(6, _cell * 0.5f), FontStyle.Bold, GraphicsUnit.Pixel);
        using var center = new StringFormat(StringFormatFlags.NoWrap | StringFormatFlags.NoClip) { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        foreach (var (cell, clue) in _game!.Puzzle.Clues)
        {
            var rect = CellRect(cell);
            var color = _palette[clue.Color];
            bool linked = _game.OwnerOf(cell) >= 0;
            Color text;
            if (linked) text = Ink(color);
            else if (Ink(color) == Color.White) text = color;   // 어두운 색: 흰 바탕에 그 색 숫자
            else
            {   // 밝은 색: 칸을 그 색으로 칠하고 어두운 숫자
                using var chip = new SolidBrush(color);
                g.FillRectangle(chip, RectangleF.Inflate(rect, -1, -1));
                text = Color.FromArgb(44, 62, 80);
            }
            using var b = new SolidBrush(text);
            g.DrawString(clue.Number.ToString(), font, b, rect, center);
        }
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        Focus();
        if (_game == null || Locked || e.Button != MouseButtons.Left) return;
        int cell = CellAt(e.Location);
        if (cell < 0) return;
        _down = cell;
        if (_game.IsClue(cell) && _game.OwnerOf(cell) < 0) { _stroke.Clear(); _stroke.Add(cell); Invalidate(); }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (_stroke.Count == 0 || _game == null) return;
        int cell = CellAt(e.Location);
        if (cell < 0 || cell == _stroke[^1]) return;
        int back = _stroke.IndexOf(cell);
        if (back >= 0) _stroke.RemoveRange(back + 1, _stroke.Count - back - 1);   // 되돌아가면 지움
        else if (_game.CanStep(_stroke, cell)) _stroke.Add(cell);
        Invalidate();
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (_game == null) return;
        int cell = CellAt(e.Location);
        bool changed = false;
        if (_stroke.Count > 0)
        {
            changed = _game.AddLink(_stroke);   // 1은 누르기만으로 연결
            _stroke.Clear();
        }
        else if (cell >= 0 && cell == _down && _game.OwnerOf(cell) >= 0 && !Locked) changed = _game.RemoveAt(cell);
        _down = -1;
        Invalidate();
        if (changed) Changed?.Invoke();
    }
}
