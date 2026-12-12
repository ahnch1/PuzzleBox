using PuzzleBox.Core.Grid;
using PuzzleBox.Gui.Imaging;

namespace PuzzleBox.Picross.Gui;

/// <summary>
/// 에디터용 작은 픽셀 판 (보기 전용): 설정대로 픽셀화한 정답 칸, 풀이로 정할 수 없는 칸은 빨간 테두리.
/// Solution: 플레이 화면과 에디터가 같은 방법으로 정답 칸을 만듦
/// </summary>
public sealed class PicrossPreview : Control
{
    GridSize _grid = new(10, 10);
    bool[] _cells = new bool[100];
    HashSet<int> _bad = new();

    public PicrossPreview()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        Size = new Size(250, 250);
    }

    /// <summary>그림(답안, 없으면 원본)을 설정대로 픽셀화한 정답 칸</summary>
    public static bool[] Solution(Bitmap image, PicrossOptions options, GridSize grid) =>
        options.Solution(Pixelate.Average(image, grid).Select(Pixelate.Luminance).ToArray());

    public void Set(GridSize grid, bool[] cells, IEnumerable<int> undetermined)
    {
        _grid = grid; _cells = cells; _bad = undetermined.ToHashSet();
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Color.FromArgb(242, 242, 247));
        float s = Math.Min((float)Width / _grid.Columns, (float)Height / _grid.Rows);
        using var ink = new SolidBrush(Color.FromArgb(44, 62, 80));
        using var line = new Pen(Color.FromArgb(200, 205, 210));
        using var bad = new Pen(Color.FromArgb(231, 76, 60), Math.Max(1.5f, s * 0.12f));
        g.FillRectangle(Brushes.White, 0, 0, s * _grid.Columns, s * _grid.Rows);
        for (int i = 0; i < _grid.Count && i < _cells.Length; i++)
        {
            var (c, r) = _grid.CellOf(i);
            var rect = new RectangleF(c * s, r * s, s, s);
            if (_cells[i]) g.FillRectangle(ink, rect);
            g.DrawRectangle(line, rect.X, rect.Y, rect.Width, rect.Height);
        }
        foreach (int i in _bad)
        {
            var (c, r) = _grid.CellOf(i);
            g.DrawRectangle(bad, c * s + 1, r * s + 1, s - 2, s - 2);
        }
    }
}
