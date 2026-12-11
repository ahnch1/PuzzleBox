namespace PuzzleBox.Core.Model;

/// <summary>
/// 퍼즐 이미지 고정 크기 (기획서 2: 이미지 크기는 일단 고정).
/// 2520은 4~9로 모두 나누어떨어지고, 1440은 4 · 5 · 6 · 8 · 9로 나누어떨어짐.
/// </summary>
public sealed record ImagePreset(string Id, string Name, int Width, int Height)
{
    public static readonly ImagePreset Square = new("square", "정사각형 (1:1)", 2520, 2520);
    public static readonly ImagePreset Landscape = new("landscape", "가로형 (16:9 근사)", 2520, 1440);
    public static readonly ImagePreset Portrait = new("portrait", "세로형 (9:16 근사)", 1440, 2520);
    public static readonly IReadOnlyList<ImagePreset> All = [Square, Landscape, Portrait];

    public double Aspect => (double)Width / Height;

    /// <summary>원본 비율에 가장 가까운 크기</summary>
    public static ImagePreset Nearest(int width, int height)
    {
        double a = Math.Log((double)width / height);
        return All.MinBy(p => Math.Abs(Math.Log(p.Aspect) - a))!;
    }

    public static ImagePreset? Find(int width, int height) => All.FirstOrDefault(p => p.Width == width && p.Height == height);

    public override string ToString() => $"{Name}  {Width}×{Height}";
}
