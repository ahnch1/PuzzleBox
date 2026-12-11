using PuzzleBox.Core.Modes;

namespace PuzzleBox.Picross;

/// <summary>피크로스: 숫자 힌트로 칸을 칠해 픽셀 그림 완성</summary>
public sealed class PicrossMode : IPuzzleMode
{
    /// <summary>파일에 저장되는 Id (바꾸지 말 것)</summary>
    public const string ModeId = "picross";

    public string Id => ModeId;
    public string DisplayName => "피크로스";
    public string Description => "숫자 힌트로 칸을 칠해 픽셀 그림 완성";
    public int Order => 4;
    public int Stage => 4;
}
