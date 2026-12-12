namespace PuzzleBox.Core.Grid;

/// <summary>격자 크기와 칸 ↔ 이미지 영역 변환 (회전 · 슬라이딩 · 노노그램 · 지뢰찾기 · 미로 공용)</summary>
public readonly record struct GridSize(int Columns, int Rows)
{
    public int Count => Columns * Rows;

    public int IndexOf(int col, int row) => row * Columns + col;
    public (int Col, int Row) CellOf(int index) => (index % Columns, index / Columns);

    /// <summary>
    /// 칸의 이미지 영역 (x, y, w, h). 나누어떨어지지 않으면 나머지를 앞쪽 칸부터 1px씩 나눠 빈틈 없이 채움.
    /// 기준 크기 2520은 4~9로 모두 나누어떨어짐 (기획서 7).
    /// </summary>
    public (int X, int Y, int W, int H) CellRect(int index, int imageWidth, int imageHeight)
    {
        var (c, r) = CellOf(index);
        int x0 = Edge(c, Columns, imageWidth), x1 = Edge(c + 1, Columns, imageWidth);
        int y0 = Edge(r, Rows, imageHeight), y1 = Edge(r + 1, Rows, imageHeight);
        return (x0, y0, x1 - x0, y1 - y0);
    }

    static int Edge(int i, int n, int length) => (int)((long)length * i / n);

    public override string ToString() => $"{Columns}×{Rows}";
}
