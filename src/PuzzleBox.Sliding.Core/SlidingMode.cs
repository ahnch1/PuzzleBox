using PuzzleBox.Core.Modes;

namespace PuzzleBox.Sliding;

/// <summary>슬라이딩 퍼즐: 빈칸 하나로 타일을 밀어 맞춤</summary>
public sealed class SlidingMode : IPuzzleMode
{
    /// <summary>파일에 저장되는 Id (바꾸지 말 것)</summary>
    public const string ModeId = "sliding";

    public string Id => ModeId;
    public string DisplayName => "슬라이딩 퍼즐";
    public string Description => "빈칸 하나로 타일을 밀어 맞춤";
    public int Order => 2;
    public int Stage => 1;
}
