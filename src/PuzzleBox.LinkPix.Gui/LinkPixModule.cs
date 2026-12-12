using PuzzleBox.Core.Modes;
using PuzzleBox.Gui.Editor;

namespace PuzzleBox.LinkPix.Gui;

/// <summary>Link-a-Pix을 셸에 붙이는 진입점</summary>
public sealed class LinkPixModule : IPuzzleModule
{
    public IPuzzleMode Mode { get; } = new LinkPixMode();
    public string Glyph => "⌇";
    public Color Accent => Color.FromArgb(214, 112, 160);
    public IPuzzlePage CreatePage() => new LinkPixPage();
    public ModeOptionsEditor? CreateOptionsEditor() => new LinkPixOptionsEditor();
}
