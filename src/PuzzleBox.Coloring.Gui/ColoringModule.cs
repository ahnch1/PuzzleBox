using PuzzleBox.Core.Modes;
using PuzzleBox.Gui.Editor;

namespace PuzzleBox.Coloring.Gui;

/// <summary>컬러링을 셸에 붙이는 진입점</summary>
public sealed class ColoringModule : IPuzzleModule
{
    public IPuzzleMode Mode { get; } = new ColoringMode();
    public string Glyph => "✎";
    public Color Accent => Color.FromArgb(236, 112, 99);
    public IPuzzlePage CreatePage() => new ColoringPage();
    public ModeOptionsEditor? CreateOptionsEditor() => new ColoringOptionsEditor();
}
