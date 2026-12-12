using PuzzleBox.Core.Modes;
using PuzzleBox.Gui.Editor;

namespace PuzzleBox.Nonogram.Gui;

/// <summary>노노그램를 셸에 붙이는 진입점</summary>
public sealed class NonogramModule : IPuzzleModule
{
    public IPuzzleMode Mode { get; } = new NonogramMode();
    public string Glyph => "▦";
    public Color Accent => Color.FromArgb(22, 139, 130);
    public IPuzzlePage CreatePage() => new NonogramPage();
    public ModeOptionsEditor? CreateOptionsEditor() => new NonogramOptionsEditor();
}
