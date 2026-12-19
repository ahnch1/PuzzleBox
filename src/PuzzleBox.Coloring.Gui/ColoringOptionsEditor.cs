using System.Text.Json.Nodes;
using PuzzleBox.Core.Grid;
using PuzzleBox.Gui.Editor;

namespace PuzzleBox.Coloring.Gui;

/// <summary>에디터 안의 컬러링 설정: 선 인식 기준(밝기), 번짐. 칠할 영역은 플레이할 때 이미지와 이 값으로 만듦</summary>
public sealed class ColoringOptionsEditor : ModeOptionsEditor
{
    readonly NumericUpDown _threshold = new() { Minimum = ColoringOptions.MinThreshold, Maximum = ColoringOptions.MaxThreshold, Increment = 10, Value = 160, Width = 60 };
    readonly NumericUpDown _bleed = new() { Minimum = 0, Maximum = ColoringOptions.MaxBleed, Value = 1, Width = 60 };
    bool _loading;

    public ColoringOptionsEditor()
    {
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        var flow = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, Dock = DockStyle.Fill };
        Control Row(string text, Control c)
        {
            var f = new FlowLayoutPanel { AutoSize = true, Margin = Padding.Empty };
            f.Controls.Add(new Label { Text = text, Width = 110, Margin = new Padding(3, 6, 3, 3) });
            f.Controls.Add(c);
            return f;
        }
        flow.Controls.AddRange([Row("선 인식 (밝기)", _threshold), Row("번짐 (픽셀)", _bleed),
            new Label { Text = "선 인식: 이보다 어두운 픽셀을 선으로 봄\n(선이 끊겨 색이 새면 높이기)\n번짐: 선 가장자리까지 칠할 폭", AutoSize = true, ForeColor = Color.Gray }]);
        Controls.Add(flow);
        _threshold.ValueChanged += (_, _) => { if (!_loading) OnChanged(); };
        _bleed.ValueChanged += (_, _) => { if (!_loading) OnChanged(); };
    }

    public override void LoadOptions(JsonObject data)
    {
        _loading = true;
        var o = ColoringOptions.FromJson(data);
        _threshold.Value = o.LineThreshold;
        _bleed.Value = o.Bleed;
        _loading = false;
    }

    public override JsonObject SaveOptions() => new ColoringOptions((int)_threshold.Value, (int)_bleed.Value).ToJson();

    public override GridSize? PreviewGrid => null;
}
