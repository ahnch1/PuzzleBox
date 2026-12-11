using PuzzleBox.Core.Modes;

namespace PuzzleBox.Rotation;

/// <summary>회전 퍼즐: 타일의 위치와 회전을 맞춤</summary>
public sealed class RotationMode : IPuzzleMode
{
    /// <summary>파일에 저장되는 Id (바꾸지 말 것)</summary>
    public const string ModeId = "rotation";

    public string Id => ModeId;
    public string DisplayName => "회전 퍼즐";
    public string Description => "타일의 위치와 회전을 맞춤";
    public int Order => 1;
    public int Stage => 1;
}
