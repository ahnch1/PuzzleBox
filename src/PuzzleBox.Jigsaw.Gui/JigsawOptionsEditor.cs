using System.Text.Json.Nodes;
using PuzzleBox.Core.Grid;
using PuzzleBox.Core.Model;
using PuzzleBox.Gui.Editor;

namespace PuzzleBox.Jigsaw.Gui;

/// <summary>에디터 안의 직소 설정: 조각 수 단계(48 / 108 / 192) → 그림 비율에 맞는 격자</summary>
public sealed class JigsawOptionsEditor : ModeOptionsEditor
{
    readonly ComboBox _pieces = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 120 };
    readonly Label _info = new() { AutoSize = true, ForeColor = Color.Gray };
    ImagePreset _preset = ImagePreset.Square;

    public JigsawOptionsEditor()
    {
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        foreach (int n in JigsawOptions.PieceSteps) _pieces.Items.Add($"{n}조각");
        _pieces.SelectedIndex = 0;
        var flow = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, Dock = DockStyle.Fill };
        var row = new FlowLayoutPanel { AutoSize = true, Margin = Padding.Empty };
        row.Controls.Add(new Label { Text = "조각 수", Width = 100, Margin = new Padding(3, 6, 3, 3) });
        row.Controls.Add(_pieces);
        flow.Controls.AddRange([row, _info]);
        Controls.Add(flow);
        _pieces.SelectedIndexChanged += (_, _) => { UpdateInfo(); OnChanged(); };
        UpdateInfo();
    }

    int Target => JigsawOptions.PieceSteps[Math.Max(0, _pieces.SelectedIndex)];
    GridSize Grid => JigsawOptions.Choose(Target, _preset.Width, _preset.Height);

    void UpdateInfo()
    {
        var g = Grid;
        _info.Text = $"{g.Columns}×{g.Rows} = {g.Count}조각, 조각 {_preset.Width / g.Columns}×{_preset.Height / g.Rows}px";
    }

    public override void SetImageSize(ImagePreset preset) { _preset = preset; UpdateInfo(); OnChanged(); }

    public override void LoadOptions(JsonObject data)
    {
        var o = JigsawOptions.FromJson(data);
        int i = Array.IndexOf(JigsawOptions.PieceSteps, o.Pieces);
        _pieces.SelectedIndex = i < 0 ? 0 : i;
        UpdateInfo();
    }

    public override JsonObject SaveOptions()
    {
        var g = Grid;
        return new JigsawOptions(Target, g.Columns, g.Rows).ToJson();
    }

    public override GridSize? PreviewGrid => Grid;
}
