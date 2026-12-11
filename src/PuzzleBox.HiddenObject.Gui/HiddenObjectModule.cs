using PuzzleBox.Core.Modes;
using PuzzleBox.Gui.Editor;

namespace PuzzleBox.HiddenObject.Gui;

/// <summary>숨은그림 찾기 를 셸에 붙이는 진입점</summary>
public sealed class HiddenObjectModule : IPuzzleModule
{
    public IPuzzleMode Mode { get; } = new HiddenObjectMode();
    public string Glyph => "⌕";
    public Color Accent => Color.FromArgb(64, 160, 196);
    public IPuzzlePage CreatePage() => new HiddenObjectPage();
    public ModeOptionsEditor? CreateOptionsEditor() => new HiddenOptionsEditor();
}
