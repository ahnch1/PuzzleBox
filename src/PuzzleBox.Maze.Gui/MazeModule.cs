using PuzzleBox.Core.Modes;
using PuzzleBox.Gui.Editor;

namespace PuzzleBox.Maze.Gui;

/// <summary>미로찾기를 셸에 붙이는 진입점</summary>
public sealed class MazeModule : IPuzzleModule
{
    public IPuzzleMode Mode { get; } = new MazeMode();
    public string Glyph => "⌖";
    public Color Accent => Color.FromArgb(200, 132, 104);
    public IPuzzlePage CreatePage() => new MazePage();
    public ModeOptionsEditor? CreateOptionsEditor() => new MazeOptionsEditor();
}
