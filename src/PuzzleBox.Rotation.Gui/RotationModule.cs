using PuzzleBox.Core.Modes;
using PuzzleBox.Gui.Editor;

namespace PuzzleBox.Rotation.Gui;

/// <summary>회전 퍼즐을 셸에 붙이는 진입점</summary>
public sealed class RotationModule : IPuzzleModule
{
    public IPuzzleMode Mode { get; } = new RotationMode();
    public string Glyph => "⟳";
    public Color Accent => Color.FromArgb(91, 141, 239);
    public IPuzzlePage CreatePage() => new RotationPage();

    public ModeOptionsEditor? CreateOptionsEditor() => new GridOptionsEditor(
        RotationOptions.MinSize, RotationOptions.MaxSize, square: false,
        data => { var o = RotationOptions.FromJson(data); return new GridEditorValues(o.Grid, o.Rotate, o.Style, o.QuantSize, o.QuantColors); },
        v => new RotationOptions(v.Grid.Columns, v.Grid.Rows, v.Check, v.Style, v.QuantSize, v.QuantColors).ToJson(),
        "회전 포함", imageStyle: true);
}
