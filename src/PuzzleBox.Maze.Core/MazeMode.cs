using PuzzleBox.Core.Modes;

namespace PuzzleBox.Maze;

/// <summary>미로찾기: 도착점에 닿으면 답안 공개</summary>
public sealed class MazeMode : IPuzzleMode
{
    /// <summary>파일에 저장되는 Id (바꾸지 말 것)</summary>
    public const string ModeId = "maze";

    public string Id => ModeId;
    public string DisplayName => "미로찾기";
    public string Description => "도착점에 닿으면 답안 공개";
    public int Order => 10;
    public int Stage => 2;
}
