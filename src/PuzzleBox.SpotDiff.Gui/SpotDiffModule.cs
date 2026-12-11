using PuzzleBox.Core.Modes;

namespace PuzzleBox.SpotDiff.Gui;

/// <summary>틀린그림 찾기 를 셸에 붙이는 진입점</summary>
public sealed class SpotDiffModule : IPuzzleModule
{
    public IPuzzleMode Mode { get; } = new SpotDiffMode();
    public string Glyph => "◫";
    public Color Accent => Color.FromArgb(232, 150, 80);
    public IPuzzlePage CreatePage() => new SpotDiffPage(Mode, Accent);
}
