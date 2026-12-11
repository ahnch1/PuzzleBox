using PuzzleBox.Core.Modes;

namespace PuzzleBox.Sliding.Gui;

/// <summary>슬라이딩 퍼즐 를 셸에 붙이는 진입점</summary>
public sealed class SlidingModule : IPuzzleModule
{
    public IPuzzleMode Mode { get; } = new SlidingMode();
    public string Glyph => "⇆";
    public Color Accent => Color.FromArgb(226, 71, 95);
    public IPuzzlePage CreatePage() => new SlidingPage(Mode, Accent);
}
