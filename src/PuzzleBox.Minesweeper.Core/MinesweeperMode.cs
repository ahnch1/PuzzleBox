using PuzzleBox.Core.Modes;

namespace PuzzleBox.Minesweeper;

/// <summary>지뢰찾기: 칸을 열 때마다 답안 이미지 공개</summary>
public sealed class MinesweeperMode : IPuzzleMode
{
    /// <summary>파일에 저장되는 Id (바꾸지 말 것)</summary>
    public const string ModeId = "mines";

    public string Id => ModeId;
    public string DisplayName => "지뢰찾기";
    public string Description => "칸을 열 때마다 답안 이미지 공개";
    public int Order => 8;
    public int Stage => 3;
}
