using PuzzleBox.Core.Modes;

namespace PuzzleBox.Coloring;

/// <summary>컬러링: 도안의 빈 곳을 팔레트 색으로 채우고 브러시로 덧칠</summary>
public sealed class ColoringMode : IPuzzleMode
{
    /// <summary>파일에 저장되는 Id (바꾸지 말 것)</summary>
    public const string ModeId = "coloring";

    public string Id => ModeId;
    public string DisplayName => "컬러링";
    public string Description => "도안을 팔레트 색으로 칠하고 브러시로 덧칠";
    public int Order => 11;
    public int Stage => 5;
}
