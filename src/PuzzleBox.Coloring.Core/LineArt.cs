namespace PuzzleBox.Coloring;

/// <summary>이미지 안의 사각형 (픽셀)</summary>
public readonly record struct PixelRect(int X, int Y, int Width, int Height)
{
    public int Right => X + Width;
    public int Bottom => Y + Height;
    public bool IsEmpty => Width <= 0 || Height <= 0;
}

/// <summary>한 영역을 칠할 픽셀: Bounds 안의 줄 우선 배열 (Inside[y * Width + x])</summary>
public sealed record RegionMask(PixelRect Bounds, bool[] Inside);

/// <summary>
/// 도안 선화 → 칠할 영역. 기준보다 어두운 픽셀은 선, 나머지는 선으로 막힌 칸(4방향 연결)마다 번호.
/// 채우기는 눌린 칸 전체를 칠하므로 이전에 칠한 색 · 붓질과 상관없이 항상 같은 영역 (기록만으로 다시 그릴 수 있음)
/// </summary>
public sealed class LineArt
{
    /// <summary>선 픽셀의 번호</summary>
    public const int Line = -1;

    readonly int[] _labels;
    readonly List<PixelRect> _bounds = new();
    readonly List<int> _areas = new();

    public int Width { get; }
    public int Height { get; }
    public int Threshold { get; }
    public int RegionCount => _bounds.Count;

    LineArt(int width, int height, int threshold)
    {
        Width = width; Height = height; Threshold = threshold;
        _labels = new int[width * height];
    }

    /// <summary>luminance: 밝기 0~255 (줄 우선, width × height)</summary>
    public static LineArt Build(byte[] luminance, int width, int height, int threshold)
    {
        if (width <= 0 || height <= 0 || luminance.Length < width * height) throw new ArgumentException("이미지 크기가 맞지 않습니다.");
        var art = new LineArt(width, height, threshold);
        var labels = art._labels;
        const int unset = int.MinValue;
        for (int i = 0; i < labels.Length; i++) labels[i] = luminance[i] < threshold ? Line : unset;

        var grow = new int[Math.Min(labels.Length, 1 << 16)];   // 칠할 픽셀 더미 (모자라면 늘림)
        for (int start = 0; start < labels.Length; start++)
        {
            if (labels[start] != unset) continue;
            int id = art._bounds.Count, area = 0;
            int minX = int.MaxValue, minY = int.MaxValue, maxX = -1, maxY = -1;
            int top = 0;
            grow[top++] = start;
            labels[start] = id;
            while (top > 0)
            {
                int p = grow[--top];
                int x = p % width, y = p / width;
                area++;
                if (x < minX) minX = x; if (x > maxX) maxX = x;
                if (y < minY) minY = y; if (y > maxY) maxY = y;
                // 이웃 4칸
                if (x > 0 && labels[p - 1] == unset) Push(p - 1);
                if (x < width - 1 && labels[p + 1] == unset) Push(p + 1);
                if (y > 0 && labels[p - width] == unset) Push(p - width);
                if (y < height - 1 && labels[p + width] == unset) Push(p + width);
            }
            art._bounds.Add(new PixelRect(minX, minY, maxX - minX + 1, maxY - minY + 1));
            art._areas.Add(area);

            void Push(int q)
            {
                labels[q] = id;
                if (top == grow.Length) Array.Resize(ref grow, grow.Length * 2);
                grow[top++] = q;
            }
        }
        return art;
    }

    public int LabelAt(int x, int y) => x < 0 || y < 0 || x >= Width || y >= Height ? Line : _labels[y * Width + x];

    public PixelRect BoundsOf(int region) => _bounds[region];
    public int AreaOf(int region) => _areas[region];

    /// <summary>(x, y)의 영역. 선 위를 눌렀으면 search 픽셀 안에서 가장 가까운 영역 (없으면 Line)</summary>
    public int RegionAt(double x, double y, int search = 6)
    {
        int cx = (int)Math.Floor(x), cy = (int)Math.Floor(y);
        int best = Line, bestD = int.MaxValue;
        for (int r = 0; r <= search && best == Line; r++)
            for (int dy = -r; dy <= r; dy++)
                for (int dx = -r; dx <= r; dx++)
                {
                    if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != r) continue;   // 고리 하나씩
                    int l = LabelAt(cx + dx, cy + dy);
                    int d = dx * dx + dy * dy;
                    if (l != Line && d < bestD) { best = l; bestD = d; }
                }
        return best;
    }

    /// <summary>영역을 칠할 픽셀. bleed: 영역에 닿은 선 픽셀을 그만큼 더 (선 가장자리 흰 테두리 없애기)</summary>
    public RegionMask Mask(int region, int bleed)
    {
        var b = _bounds[region];
        int x0 = Math.Max(0, b.X - bleed), y0 = Math.Max(0, b.Y - bleed);
        int x1 = Math.Min(Width, b.Right + bleed), y1 = Math.Min(Height, b.Bottom + bleed);
        int w = x1 - x0, h = y1 - y0;
        var inside = new bool[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                inside[y * w + x] = _labels[(y + y0) * Width + x + x0] == region;
        for (int k = 0; k < bleed; k++)
        {
            var next = (bool[])inside.Clone();
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int i = y * w + x;
                    if (inside[i] || _labels[(y + y0) * Width + x + x0] != Line) continue;
                    if ((x > 0 && inside[i - 1]) || (x < w - 1 && inside[i + 1]) || (y > 0 && inside[i - w]) || (y < h - 1 && inside[i + w]))
                        next[i] = true;
                }
            inside = next;
        }
        return new RegionMask(new PixelRect(x0, y0, w, h), inside);
    }
}
