namespace PuzzleBox.Picross;

/// <summary>피크로스 설정 (기획서 3.4)</summary>
public sealed record PicrossOptions(int Size = 10, float Threshold = 0.5f)
{
    public static readonly int[] Sizes = [10, 15, 20, 25];
}
