using PuzzleBox.Core.Modes;

namespace PuzzleBox.Territory;

/// <summary>땅따먹기: 선을 그어 영역을 가두고 답안 공개</summary>
public sealed class TerritoryMode : IPuzzleMode
{
    /// <summary>파일에 저장되는 Id (바꾸지 말 것)</summary>
    public const string ModeId = "territory";

    public string Id => ModeId;
    public string DisplayName => "땅따먹기";
    public string Description => "선을 그어 영역을 가두고 답안 공개";
    public int Order => 9;
    public int Stage => 4;
}
