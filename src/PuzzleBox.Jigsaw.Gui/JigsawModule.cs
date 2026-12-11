using PuzzleBox.Core.Modes;

namespace PuzzleBox.Jigsaw.Gui;

/// <summary>직소 퍼즐 를 셸에 붙이는 진입점</summary>
public sealed class JigsawModule : IPuzzleModule
{
    public IPuzzleMode Mode { get; } = new JigsawMode();
    public string Glyph => "✂";
    public Color Accent => Color.FromArgb(233, 162, 59);
    public IPuzzlePage CreatePage() => new JigsawPage(Mode, Accent);
}
