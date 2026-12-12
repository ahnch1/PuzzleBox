using PuzzleBox.Core.Modes;

namespace PuzzleBox.LinkPix;

/// <summary>Link-a-Pix: 같은 숫자 두 칸을 그 길이의 경로로 연결</summary>
public sealed class LinkPixMode : IPuzzleMode
{
    /// <summary>파일에 저장되는 Id (바꾸지 말 것)</summary>
    public const string ModeId = "linkpix";

    public string Id => ModeId;
    public string DisplayName => "Link-a-Pix";
    public string Description => "같은 숫자 두 칸을 그 길이의 경로로 연결";
    public int Order => 5;
    public int Stage => 4;
}
