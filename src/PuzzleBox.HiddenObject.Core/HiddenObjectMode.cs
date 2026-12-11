using PuzzleBox.Core.Modes;

namespace PuzzleBox.HiddenObject;

/// <summary>숨은그림 찾기: 그림 속에 숨긴 아이템 찾기</summary>
public sealed class HiddenObjectMode : IPuzzleMode
{
    /// <summary>파일에 저장되는 Id (바꾸지 말 것)</summary>
    public const string ModeId = "hidden";

    public string Id => ModeId;
    public string DisplayName => "숨은그림 찾기";
    public string Description => "그림 속에 숨긴 아이템 찾기";
    public int Order => 6;
    public int Stage => 2;
}
