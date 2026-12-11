using PuzzleBox.Core.Modes;
using PuzzleBox.Gui.Editor;

namespace PuzzleBox.Jigsaw.Gui;

/// <summary>직소 퍼즐을 셸에 붙이는 진입점</summary>
public sealed class JigsawModule : IPuzzleModule
{
    public IPuzzleMode Mode { get; } = new JigsawMode();
    public string Glyph => "✂";
    public Color Accent => Color.FromArgb(233, 162, 59);
    public IPuzzlePage CreatePage() => new JigsawPage();
    public ModeOptionsEditor? CreateOptionsEditor() => new JigsawOptionsEditor();
}
