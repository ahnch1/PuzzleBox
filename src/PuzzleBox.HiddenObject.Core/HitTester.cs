namespace PuzzleBox.HiddenObject;

/// <summary>
/// 찾기 판정 (기획서 3.6): 터치 지점이 아이템 마스크 · 외곽선 안이면 정답.
/// 작은 아이템은 판정 영역을 넓힘: 여유 = max(아이템 크기 × padding, minRadius).
/// </summary>
public static class HitTester
{
    /// <summary>아이템까지 거리 판정. pad: 아이템 크기 대비 여유 비율, minRadius: 최소 여유(px)</summary>
    public static bool Hit(HiddenItem item, double x, double y, double pad, double minRadius)
    {
        double size = Size(item);
        double radius = Math.Max(size * pad, minRadius - size / 2);
        if (radius < 0) radius = 0;
        if (Inside(item, x, y)) return true;
        return radius > 0 && Distance(item, x, y) <= radius;
    }

    /// <summary>판정 영역까지 거리 (px). 마스크는 채워진 칸 중심, 외곽선은 변까지</summary>
    public static double Distance(HiddenItem item, double x, double y)
    {
        double best = double.MaxValue;
        if (item.IsOutline)
        {
            var p = item.Outline!;
            for (int i = 0, j = p.Count - 1; i < p.Count; j = i++)
                best = Math.Min(best, SegmentDistance(x, y, p[j][0], p[j][1], p[i][0], p[i][1]));
            return best;
        }
        int n = item.MaskSize > 0 && item.Mask != null ? item.MaskSize : 1;
        var bits = n > 1 || item.Mask != null ? MaskBits.Decode(item.Mask!, n) : [true];
        double w = item.Width * item.Scale, h = item.Height * item.Scale;
        double a = item.Rotation * Math.PI / 180, cos = Math.Cos(a), sin = Math.Sin(a);
        for (int v = 0; v < n; v++)
            for (int u = 0; u < n; u++)
            {
                if (!bits[v * n + u]) continue;
                double lu = (u + 0.5) / n - 0.5, lv = (v + 0.5) / n - 0.5;
                if (item.FlipX) lu = -lu;
                double lx = lu * w, ly = lv * h;
                double px = item.X + lx * cos - ly * sin, py = item.Y + lx * sin + ly * cos;
                best = Math.Min(best, Math.Sqrt((px - x) * (px - x) + (py - y) * (py - y)));
            }
        return best;
    }

    static double SegmentDistance(double x, double y, double x0, double y0, double x1, double y1)
    {
        double dx = x1 - x0, dy = y1 - y0, len = dx * dx + dy * dy;
        double t = len == 0 ? 0 : Math.Clamp(((x - x0) * dx + (y - y0) * dy) / len, 0, 1);
        double px = x0 + t * dx - x, py = y0 + t * dy - y;
        return Math.Sqrt(px * px + py * py);
    }

    /// <summary>배치된 크기 (긴 변, px)</summary>
    public static double Size(HiddenItem item)
    {
        if (item.IsOutline)
        {
            var (x0, y0, x1, y1) = Bounds(item);
            return Math.Max(x1 - x0, y1 - y0);
        }
        return Math.Max(item.Width, item.Height) * item.Scale;
    }

    /// <summary>배치된 영역 (이미지 좌표, 회전 포함 외접 사각형)</summary>
    public static (double X0, double Y0, double X1, double Y1) Bounds(HiddenItem item)
    {
        if (item.IsOutline)
            return (item.Outline!.Min(p => p[0]), item.Outline!.Min(p => p[1]), item.Outline!.Max(p => p[0]), item.Outline!.Max(p => p[1]));
        double hw = item.Width * item.Scale / 2, hh = item.Height * item.Scale / 2;
        double a = item.Rotation * Math.PI / 180, c = Math.Abs(Math.Cos(a)), s = Math.Abs(Math.Sin(a));
        double ex = hw * c + hh * s, ey = hw * s + hh * c;
        return (item.X - ex, item.Y - ey, item.X + ex, item.Y + ey);
    }

    public static bool Inside(HiddenItem item, double x, double y) =>
        item.IsOutline ? InPolygon(item.Outline!, x, y) : InMask(item, x, y);

    /// <summary>이미지 좌표 → 아이템 안 좌표 (0~1) → 마스크 비트</summary>
    static bool InMask(HiddenItem item, double x, double y)
    {
        if (item.Width <= 0 || item.Height <= 0 || item.Scale <= 0) return false;
        double a = -item.Rotation * Math.PI / 180;
        double dx = x - item.X, dy = y - item.Y;
        double lx = dx * Math.Cos(a) - dy * Math.Sin(a), ly = dx * Math.Sin(a) + dy * Math.Cos(a);
        double u = lx / (item.Width * item.Scale) + 0.5, v = ly / (item.Height * item.Scale) + 0.5;
        if (item.FlipX) u = 1 - u;
        if (u < 0 || u >= 1 || v < 0 || v >= 1) return false;
        if (item.Mask == null || item.MaskSize <= 0) return true;   // 마스크 없으면 사각형 전체
        var bits = MaskBits.Decode(item.Mask, item.MaskSize);
        return bits[(int)(v * item.MaskSize) * item.MaskSize + (int)(u * item.MaskSize)];
    }

    static bool InPolygon(List<double[]> poly, double x, double y)
    {
        bool inside = false;
        for (int i = 0, j = poly.Count - 1; i < poly.Count; j = i++)
        {
            double xi = poly[i][0], yi = poly[i][1], xj = poly[j][0], yj = poly[j][1];
            if ((yi > y) != (yj > y) && x < (xj - xi) * (y - yi) / (yj - yi) + xi) inside = !inside;
        }
        return inside;
    }
}

/// <summary>판정 마스크 ↔ base64 (1비트/칸). 같은 문자열은 캐시</summary>
public static class MaskBits
{
    static readonly Dictionary<string, bool[]> Cache = new();

    public static string Encode(bool[] bits)
    {
        var bytes = new byte[(bits.Length + 7) / 8];
        for (int i = 0; i < bits.Length; i++) if (bits[i]) bytes[i >> 3] |= (byte)(1 << (i & 7));
        return Convert.ToBase64String(bytes);
    }

    public static bool[] Decode(string mask, int size)
    {
        lock (Cache)
        {
            if (Cache.TryGetValue(mask, out var c) && c.Length == size * size) return c;
            var bytes = Convert.FromBase64String(mask);
            var bits = new bool[size * size];
            for (int i = 0; i < bits.Length && (i >> 3) < bytes.Length; i++) bits[i] = (bytes[i >> 3] & (1 << (i & 7))) != 0;
            Cache[mask] = bits;
            return bits;
        }
    }
}
