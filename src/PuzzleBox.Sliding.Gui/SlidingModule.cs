using PuzzleBox.Core.Modes;
using PuzzleBox.Gui.Editor;

namespace PuzzleBox.Sliding.Gui;

/// <summary>슬라이딩 퍼즐을 셸에 붙이는 진입점</summary>
public sealed class SlidingModule : IPuzzleModule
{
    public IPuzzleMode Mode { get; } = new SlidingMode();
    public string Glyph => "⇆";
    public Color Accent => Color.FromArgb(226, 71, 95);
    public IPuzzlePage CreatePage() => new SlidingPage();

    public ModeOptionsEditor? CreateOptionsEditor() => new GridOptionsEditor(
        SlidingOptions.MinSize, SlidingOptions.MaxSize, square: true,
        data => SlidingOptions.FromJson(data).Grid,
        (grid, _) => new SlidingOptions(grid.Columns).ToJson());
}
