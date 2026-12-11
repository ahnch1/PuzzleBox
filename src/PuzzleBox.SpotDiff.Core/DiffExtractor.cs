namespace PuzzleBox.SpotDiff;

/// <summary>
/// 원본/답안 픽셀 차이로 다른 곳 후보 자동 추출 (기획서 3.7). UI 무관 — BGRA 바이트 배열을 받음.
///   1. block×block 칸마다 채널 차이 최대값의 평균 → threshold 넘는 칸
///   2. merge px 이내 칸은 하나로 (팽창)
///   3. 연결된 칸 묶음 → 사각형, 실제 차이 픽셀 수가 minPixels 미만이면 버림
/// </summary>
public static class DiffExtractor
{
    public static List<DiffRegion> Extract(byte[] a, byte[] b, int width, int height, int threshold, int minPixels, int merge = 24, int block = 4)
    {
        if (a.Length != b.Length || a.Length < width * height * 4) throw new ArgumentException("두 이미지 크기가 다릅니다.");
        int cw = (width + block - 1) / block, ch = (height + block - 1) / block;
        var count = new int[cw * ch];   // 칸마다 차이 큰 픽셀 수
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                int p = (y * width + x) * 4;
                int d = Math.Max(Math.Abs(a[p] - b[p]), Math.Max(Math.Abs(a[p + 1] - b[p + 1]), Math.Abs(a[p + 2] - b[p + 2])));
                if (d > threshold) count[y / block * cw + x / block]++;
            }

        // 팽창: merge 거리 이내 칸을 이어 붙임
        int r = Math.Max(0, merge / block);
        var hot = new bool[count.Length];
        for (int cy = 0; cy < ch; cy++)
            for (int cx = 0; cx < cw; cx++)
            {
                if (count[cy * cw + cx] == 0) continue;
                for (int dy = -r; dy <= r; dy++)
                    for (int dx = -r; dx <= r; dx++)
                    {
                        int nx = cx + dx, ny = cy + dy;
                        if (nx >= 0 && ny >= 0 && nx < cw && ny < ch) hot[ny * cw + nx] = true;
                    }
            }

        var regions = new List<DiffRegion>();
        var seen = new bool[hot.Length];
        var queue = new Queue<int>();
        for (int start = 0; start < hot.Length; start++)
        {
            if (!hot[start] || seen[start]) continue;
            int x0 = int.MaxValue, y0 = int.MaxValue, x1 = -1, y1 = -1, pixels = 0;
            seen[start] = true;
            queue.Enqueue(start);
            while (queue.Count > 0)
            {
                int i = queue.Dequeue(), cx = i % cw, cy = i / cw;
                if (count[i] > 0)   // 팽창으로 붙은 칸은 영역 크기에 넣지 않음
                {
                    pixels += count[i];
                    x0 = Math.Min(x0, cx); y0 = Math.Min(y0, cy); x1 = Math.Max(x1, cx); y1 = Math.Max(y1, cy);
                }
                foreach (int n in Neighbors(i, cw, ch)) if (hot[n] && !seen[n]) { seen[n] = true; queue.Enqueue(n); }
            }
            if (pixels < minPixels || x1 < 0) continue;
            double rx = x0 * block, ry = y0 * block;
            double rw = Math.Min(width, (x1 + 1) * block) - rx, rh = Math.Min(height, (y1 + 1) * block) - ry;
            regions.Add(new DiffRegion($"d{regions.Count + 1}", rx, ry, rw, rh));
        }
        return regions;
    }

    static IEnumerable<int> Neighbors(int i, int w, int h)
    {
        int x = i % w, y = i / w;
        if (x > 0) yield return i - 1;
        if (x < w - 1) yield return i + 1;
        if (y > 0) yield return i - w;
        if (y < h - 1) yield return i + w;
    }

    /// <summary>여러 영역을 감싸는 하나로 (병합)</summary>
    public static DiffRegion Merge(IReadOnlyList<DiffRegion> regions, string id)
    {
        double x0 = regions.Min(r => r.X), y0 = regions.Min(r => r.Y);
        double x1 = regions.Max(r => r.X + r.Width), y1 = regions.Max(r => r.Y + r.Height);
        return new DiffRegion(id, x0, y0, x1 - x0, y1 - y0);
    }
}
