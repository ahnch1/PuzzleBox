using PuzzleBox.Core.Modes;

namespace PuzzleBox.Picross.Gui;

/// <summary>피크로스 를 셸에 붙이는 진입점</summary>
public sealed class PicrossModule : IPuzzleModule
{
    public IPuzzleMode Mode { get; } = new PicrossMode();
    public string Glyph => "▦";
    public Color Accent => Color.FromArgb(22, 139, 130);
    public IPuzzlePage CreatePage() => new PicrossPage(Mode, Accent);
}
