using PuzzleBox.Core.Modes;

namespace PuzzleBox.Rotation.Gui;

/// <summary>회전 퍼즐 를 셸에 붙이는 진입점</summary>
public sealed class RotationModule : IPuzzleModule
{
    public IPuzzleMode Mode { get; } = new RotationMode();
    public string Glyph => "⟳";
    public Color Accent => Color.FromArgb(91, 141, 239);
    public IPuzzlePage CreatePage() => new RotationPage(Mode, Accent);
}
