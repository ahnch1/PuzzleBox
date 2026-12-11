using PuzzleBox.Core.Modes;

namespace PuzzleBox.LinkPix;

/// <summary>같은 값 연결: 같은 숫자 두 칸을 그 길이의 경로로 연결</summary>
public sealed class LinkPixMode : IPuzzleMode
{
    /// <summary>파일에 저장되는 Id (바꾸지 말 것)</summary>
    public const string ModeId = "linkpix";

    public string Id => ModeId;
    public string DisplayName => "같은 값 연결";
    public string Description => "같은 숫자 두 칸을 그 길이의 경로로 연결";
    public int Order => 5;
    public int Stage => 4;
}
