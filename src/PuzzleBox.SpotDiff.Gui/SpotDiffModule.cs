using PuzzleBox.Core.Modes;
using PuzzleBox.Gui.Editor;

namespace PuzzleBox.SpotDiff.Gui;

/// <summary>틀린그림 찾기를 셸에 붙이는 진입점</summary>
public sealed class SpotDiffModule : IPuzzleModule
{
    public IPuzzleMode Mode { get; } = new SpotDiffMode();
    public string Glyph => "◫";
    public Color Accent => Color.FromArgb(232, 150, 80);
    public IPuzzlePage CreatePage() => new SpotDiffPage();
    public ModeOptionsEditor? CreateOptionsEditor() => new SpotDiffOptionsEditor();
}
