using System.Text.Json.Nodes;
using PuzzleBox.Core.Grid;
using PuzzleBox.Gui.Editor;
using PuzzleBox.Gui.Imaging;

namespace PuzzleBox.Minesweeper.Gui;

/// <summary>
/// 에디터 안의 지뢰찾기 설정: 칸 수(10~30), 지뢰 수, 목숨, 추측 없는 배치, 지뢰 배치(무작위 / 그림 모양 안 / 밖).
/// 모양 마스크는 저장할 때 답안 그림(없으면 원본)에서 만듦
/// </summary>
public sealed class MinesweeperOptionsEditor : ModeOptionsEditor
{
    readonly NumericUpDown _cols = Num(MinesweeperOptions.MinSize, MinesweeperOptions.MaxSize, 10),
        _rows = Num(MinesweeperOptions.MinSize, MinesweeperOptions.MaxSize, 10),
        _mines = Num(1, 891, 15), _lives = Num(1, MinesweeperOptions.MaxLives, 3);
    readonly CheckBox _noGuess = new() { Text = "추측 없이 풀리는 배치 (자동 검사)", AutoSize = true, Checked = true };
    readonly ComboBox _placement = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 150 };
    readonly Label _info = new() { AutoSize = true, ForeColor = Color.Gray, MaximumSize = new Size(260, 0) };
    bool _loading;

    static NumericUpDown Num(int min, int max, int v) => new() { Minimum = min, Maximum = max, Value = v, Width = 70 };

    public MinesweeperOptionsEditor()
    {
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        _placement.Items.AddRange(["무작위", "그림 모양 안에", "그림 모양 밖에"]);
        _placement.SelectedIndex = 0;
        var flow = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, Dock = DockStyle.Fill };
        Control Row(string text, Control c)
        {
            var f = new FlowLayoutPanel { AutoSize = true, Margin = Padding.Empty };
            f.Controls.Add(new Label { Text = text, Width = 100, Margin = new Padding(3, 6, 3, 3) });
            f.Controls.Add(c);
            return f;
        }
        flow.Controls.AddRange([Row("가로 칸", _cols), Row("세로 칸", _rows), Row("지뢰 수", _mines), Row("목숨", _lives), _noGuess, Row("지뢰 배치", _placement), _info]);
        Controls.Add(flow);
        foreach (var n in new[] { _cols, _rows, _mines, _lives }) n.ValueChanged += (_, _) => Notify();
        _noGuess.CheckedChanged += (_, _) => Notify();
        _placement.SelectedIndexChanged += (_, _) => Notify();
        UpdateInfo();
    }

    void Notify()
    {
        if (_loading) return;
        _mines.Maximum = _cols.Value * _rows.Value - 9;
        UpdateInfo();
        OnChanged();
    }

    void UpdateInfo()
    {
        decimal ratio = _mines.Value * 100 / (_cols.Value * _rows.Value);
        _info.Text = $"지뢰 {ratio:0}% (쉬움 ~12% · 보통 ~16% · 어려움 ~20%)"
            + (_placement.SelectedIndex > 0 ? "\n모양은 답안 그림(없으면 원본)의 배경과 다른 부분" : "")
            + (_noGuess.Checked && ratio > 22 ? "\n지뢰가 많으면 추측 없는 배치를 못 찾을 수 있음" : "");
    }

    public override void LoadOptions(JsonObject data)
    {
        _loading = true;
        var o = MinesweeperOptions.FromJson(data);
        _cols.Value = o.Columns; _rows.Value = o.Rows;
        _mines.Maximum = o.Columns * o.Rows - 9;
        _mines.Value = o.Mines; _lives.Value = o.Lives;
        _noGuess.Checked = o.NoGuess;
        _placement.SelectedIndex = (int)o.Placement;
        _loading = false;
        UpdateInfo();
    }

    public override JsonObject SaveOptions()
    {
        var placement = (MinePlacement)_placement.SelectedIndex;
        string? mask = null;
        if (placement != MinePlacement.Random)
        {
            using var image = AnswerProvider?.Invoke() ?? ImageProvider?.Invoke();
            if (image != null) mask = CellMask.Encode(ShapeMask.Build(image, (int)_cols.Value, (int)_rows.Value));
        }
        return new MinesweeperOptions((int)_cols.Value, (int)_rows.Value, (int)_mines.Value, (int)_lives.Value, _noGuess.Checked, placement, mask).ToJson();
    }

    public override GridSize? PreviewGrid => new((int)_cols.Value, (int)_rows.Value);
}
