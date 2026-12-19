using PuzzleBox.Coloring.Brushes;

namespace PuzzleBox.Coloring;

public enum ColoringOpKind { Fill, Stroke }

/// <summary>
/// 칠하기 한 번. 채우기: 누른 곳(X, Y)의 영역을 Color로 (영역은 LineArt로 다시 찾음).
/// 붓질: 브러시 · 색 · 굵기 · 입력점(Points: x, y, 시간 ms 차례로). OverLines면 선 위에 칠함 (아니면 선 아래 색 층).
/// Seed: 질감 · 입자 난수 (같은 기록 → 같은 그림)
/// </summary>
public sealed record ColoringOp(
    ColoringOpKind Kind, uint Color, int X = 0, int Y = 0,
    BrushKind Brush = BrushKind.Ballpen, float Width = 0, bool OverLines = false, ulong Seed = 0, int[]? Points = null)
{
    public static ColoringOp Fill(int x, int y, uint color) => new(ColoringOpKind.Fill, color | 0xFF000000, x, y);

    public static ColoringOp Stroke(BrushKind brush, uint color, float width, bool overLines, ulong seed, int[] points) =>
        new(ColoringOpKind.Stroke, color | 0xFF000000, Brush: brush, Width: width, OverLines: overLines, Seed: seed, Points: points);

    /// <summary>저장된 값이 쓸 만한지 (이미지 크기 안)</summary>
    public bool IsValid(int width, int height) => Kind switch
    {
        ColoringOpKind.Fill => X >= 0 && Y >= 0 && X < width && Y < height,
        ColoringOpKind.Stroke => Points is { Length: >= 3 } && Points.Length % 3 == 0 && Width > 0,
        _ => false,
    };
}
