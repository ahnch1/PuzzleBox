namespace PuzzleBox.Jigsaw;

/// <summary>직소 퍼즐 설정 (기획서 3.3: 조각 수 단계는 결정 필요)</summary>
public sealed record JigsawOptions(int Pieces = 48)
{
    public static readonly int[] PieceSteps = [48, 108, 192];
}
