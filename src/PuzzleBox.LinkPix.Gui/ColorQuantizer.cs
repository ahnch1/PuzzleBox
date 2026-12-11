namespace PuzzleBox.LinkPix.Gui;

/// <summary>
/// 칸 색을 k가지로 줄임 (k-평균, 시작점은 밝기 순으로 고르게 → 같은 그림이면 늘 같은 결과).
/// 결과 팔레트는 밝은 색부터
/// </summary>
public static class ColorQuantizer
{
    public static (Color[] Palette, int[] Index) Reduce(Color[] cells, int k)
    {
        var sorted = cells.OrderBy(Lum).ToArray();
        var centers = Enumerable.Range(0, k).Select(i => ToVec(sorted[(int)((i + 0.5) * sorted.Length / k)])).ToArray();
        var index = new int[cells.Length];
        var vecs = cells.Select(ToVec).ToArray();
        for (int iter = 0; iter < 20; iter++)
        {
            bool changed = false;
            for (int i = 0; i < vecs.Length; i++)
            {
                int best = 0;
                double bestD = double.MaxValue;
                for (int c = 0; c < k; c++) { double d = Dist(vecs[i], centers[c]); if (d < bestD) { bestD = d; best = c; } }
                if (index[i] != best) { index[i] = best; changed = true; }
            }
            for (int c = 0; c < k; c++)
            {
                var members = Enumerable.Range(0, vecs.Length).Where(i => index[i] == c).ToList();
                if (members.Count == 0) continue;
                centers[c] = (members.Average(i => vecs[i].R), members.Average(i => vecs[i].G), members.Average(i => vecs[i].B));
            }
            if (!changed && iter > 0) break;
        }
        // 쓰인 색만, 밝은 색부터
        var used = Enumerable.Range(0, k).Where(c => index.Contains(c)).OrderByDescending(c => Lum(centers[c])).ToList();
        var palette = used.Select(c => Color.FromArgb((int)centers[c].R, (int)centers[c].G, (int)centers[c].B)).ToArray();
        var remap = new int[k];
        for (int i = 0; i < used.Count; i++) remap[used[i]] = i;
        return (palette, index.Select(i => remap[i]).ToArray());
    }

    static (double R, double G, double B) ToVec(Color c) => (c.R, c.G, c.B);
    static double Dist((double R, double G, double B) a, (double R, double G, double B) b) =>
        (a.R - b.R) * (a.R - b.R) * 0.3 + (a.G - b.G) * (a.G - b.G) * 0.59 + (a.B - b.B) * (a.B - b.B) * 0.11;
    static double Lum(Color c) => 0.299 * c.R + 0.587 * c.G + 0.114 * c.B;
    static double Lum((double R, double G, double B) c) => 0.299 * c.R + 0.587 * c.G + 0.114 * c.B;
}
