namespace PuzzleBox.Sliding;

/// <summary>슬라이딩 퍼즐 설정 (기획서 3.2: 4×4, 5×5 ~ 9×9)</summary>
public sealed record SlidingOptions(int Size = 4)
{
    public const int MinSize = 4, MaxSize = 9;
}
