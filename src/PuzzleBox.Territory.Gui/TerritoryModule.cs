using PuzzleBox.Core.Modes;

namespace PuzzleBox.Territory.Gui;

/// <summary>땅따먹기 를 셸에 붙이는 진입점</summary>
public sealed class TerritoryModule : IPuzzleModule
{
    public IPuzzleMode Mode { get; } = new TerritoryMode();
    public string Glyph => "⬚";
    public Color Accent => Color.FromArgb(76, 175, 110);
    public IPuzzlePage CreatePage() => new TerritoryPage(Mode, Accent);
}
