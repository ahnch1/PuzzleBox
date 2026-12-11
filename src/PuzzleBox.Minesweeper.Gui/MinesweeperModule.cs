using PuzzleBox.Core.Modes;

namespace PuzzleBox.Minesweeper.Gui;

/// <summary>지뢰찾기 를 셸에 붙이는 진입점</summary>
public sealed class MinesweeperModule : IPuzzleModule
{
    public IPuzzleMode Mode { get; } = new MinesweeperMode();
    public string Glyph => "✹";
    public Color Accent => Color.FromArgb(108, 92, 231);
    public IPuzzlePage CreatePage() => new MinesweeperPage(Mode, Accent);
}
