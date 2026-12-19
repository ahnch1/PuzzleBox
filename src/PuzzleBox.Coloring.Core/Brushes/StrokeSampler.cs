namespace PuzzleBox.Coloring.Brushes;

/// <summary>그리기용 표본점 (이미지 픽셀). Dist: 획 시작부터의 길이</summary>
public readonly record struct StrokeSample(float X, float Y, float Width, float Dist);

/// <summary>
/// 입력점 (x, y, 시간 ms) → 그리기용 표본점 (MyNote StrokeSampler를 마우스용으로 줄임: 필압 · 기울기 없음).
/// 1) 너무 가까운 점 정리 2) 속도로 굵기 (빠르면 가늘게, 완만하게) 3) Catmull-Rom 보간 4) 붓은 시작 · 끝을 뾰족하게
/// </summary>
public static class StrokeSampler
{
    const float MinGap = 0.75f;
    /// <summary>이 속도(px/ms) 이상이면 가장 가늘게</summary>
    const float FastSpeed = 3f;

    /// <param name="points">x, y, t 를 차례로 (점마다 3개)</param>
    /// <param name="finished">끝난 획이면 끝도 뾰족하게 (그리는 중에는 시작만)</param>
    public static List<StrokeSample> Build(IReadOnlyList<int> points, BrushInfo info, float baseWidth, bool finished = true)
    {
        var raw = new List<(float X, float Y, float T)>();
        for (int i = 0; i + 2 < points.Count; i += 3)
        {
            var p = ((float)points[i], (float)points[i + 1], (float)points[i + 2]);
            if (raw.Count == 0 || Dist(raw[^1], p) >= MinGap) raw.Add(p);
        }
        var result = new List<StrokeSample>(raw.Count * 3);
        if (raw.Count == 0) return result;
        baseWidth = Math.Clamp(baseWidth, BrushInfo.MinWidth, BrushInfo.MaxWidth);

        // 속도 → 굵기
        var widths = new float[raw.Count];
        float speed = 0, prev = baseWidth;
        for (int i = 0; i < raw.Count; i++)
        {
            if (i > 0)
            {
                float dt = raw[i].T - raw[i - 1].T;
                if (dt > 0)
                {
                    float v = Dist(raw[i - 1], raw[i]) / dt;
                    speed = i == 1 ? v : speed * 0.7f + v * 0.3f;
                }
            }
            float w = baseWidth * (1 - (1 - info.MinSpeedFactor) * Math.Clamp(speed / FastSpeed, 0, 1));
            prev = widths[i] = i == 0 ? w : prev * 0.6f + w * 0.4f;
        }

        result.Add(new StrokeSample(raw[0].X, raw[0].Y, widths[0], 0));
        float dist = 0, lastX = raw[0].X, lastY = raw[0].Y;
        float step = Math.Max(0.5f, baseWidth * 0.2f);
        for (int i = 0; i < raw.Count - 1; i++)
        {
            var a = raw[Math.Max(i - 1, 0)];
            var b = raw[i];
            var c = raw[i + 1];
            var d = raw[Math.Min(i + 2, raw.Count - 1)];
            int steps = Math.Clamp((int)MathF.Ceiling(Dist(b, c) / step), 1, 32);
            for (int s = 1; s <= steps; s++)
            {
                float t = (float)s / steps;
                float x = CatmullRom(a.X, b.X, c.X, d.X, t), y = CatmullRom(a.Y, b.Y, c.Y, d.Y, t);
                dist += MathF.Sqrt((x - lastX) * (x - lastX) + (y - lastY) * (y - lastY));
                lastX = x; lastY = y;
                result.Add(new StrokeSample(x, y, widths[i] + (widths[i + 1] - widths[i]) * t, dist));
            }
        }

        if (info.TaperWidths > 0 && result.Count > 1) Taper(result, info.TaperWidths * baseWidth, finished);
        return result;
    }

    /// <summary>시작 · 끝을 뾰족하게 (짧은 획은 비율만큼만)</summary>
    static void Taper(List<StrokeSample> s, float length, bool finished)
    {
        float total = s[^1].Dist;
        length = Math.Min(length, total / 2);
        if (length <= 0) return;
        for (int i = 0; i < s.Count; i++)
        {
            float f = Smooth(s[i].Dist / length);
            if (finished) f = Math.Min(f, Smooth((total - s[i].Dist) / length));
            s[i] = s[i] with { Width = s[i].Width * (0.2f + 0.8f * f) };
        }
    }

    static float Smooth(float t)
    {
        t = Math.Clamp(t, 0, 1);
        return t * t * (3 - 2 * t);
    }

    static float CatmullRom(float p0, float p1, float p2, float p3, float t)
    {
        float t2 = t * t, t3 = t2 * t;
        return 0.5f * (2 * p1 + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t2 + (-p0 + 3 * p1 - 3 * p2 + p3) * t3);
    }

    static float Dist((float X, float Y, float T) a, (float X, float Y, float T) b) =>
        MathF.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));
}
