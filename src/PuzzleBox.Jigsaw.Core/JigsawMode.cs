using PuzzleBox.Core.Modes;

namespace PuzzleBox.Jigsaw;

/// <summary>직소 퍼즐: 조각을 맞춰 붙이고 묶음째 이동</summary>
public sealed class JigsawMode : IPuzzleMode
{
    /// <summary>파일에 저장되는 Id (바꾸지 말 것)</summary>
    public const string ModeId = "jigsaw";

    public string Id => ModeId;
    public string DisplayName => "직소 퍼즐";
    public string Description => "조각을 맞춰 붙이고 묶음째 이동";
    public int Order => 3;
    public int Stage => 3;
}
