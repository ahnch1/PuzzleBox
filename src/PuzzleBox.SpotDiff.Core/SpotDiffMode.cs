using PuzzleBox.Core.Modes;

namespace PuzzleBox.SpotDiff;

/// <summary>틀린그림 찾기: 두 그림의 다른 곳 찾기</summary>
public sealed class SpotDiffMode : IPuzzleMode
{
    /// <summary>파일에 저장되는 Id (바꾸지 말 것)</summary>
    public const string ModeId = "spotdiff";

    public string Id => ModeId;
    public string DisplayName => "틀린그림 찾기";
    public string Description => "두 그림의 다른 곳 찾기";
    public int Order => 7;
    public int Stage => 2;
}
