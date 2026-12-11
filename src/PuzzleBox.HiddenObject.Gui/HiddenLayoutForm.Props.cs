namespace PuzzleBox.HiddenObject.Gui;

/// <summary>숨은그림 배치 창: 오른쪽 목록 · 버튼 · 선택한 항목 속성</summary>
public sealed partial class HiddenLayoutForm
{
    readonly TextBox _name = new() { Width = 250 };
    readonly NumericUpDown _scale = Num(2, 800, 100), _rotation = Num(-180, 180, 0), _opacity = Num(10, 100, 100),
        _feather = Num(0, 40, 0), _color = Num(0, 100, 0);
    readonly CheckBox _flip = new() { Text = "좌우 반전", AutoSize = true };
    readonly CheckBox _showHit = new() { Text = "판정 영역 보기", AutoSize = true };
    readonly List<Control> _itemProps = new();

    static NumericUpDown Num(int min, int max, int value) => new() { Minimum = min, Maximum = max, Value = value, Width = 70 };

    Control BuildSide()
    {
        var side = new FlowLayoutPanel { Dock = DockStyle.Right, Width = 290, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true, Padding = new Padding(10), BackColor = Color.White };
        Button Btn(string t, Action a) { var b = new Button { Text = t, AutoSize = true }; b.Click += (_, _) => a(); return b; }
        FlowLayoutPanel Row(params Control[] cs) { var f = new FlowLayoutPanel { AutoSize = true, WrapContents = true, MaximumSize = new Size(270, 0), Margin = Padding.Empty }; f.Controls.AddRange(cs); return f; }
        Label Head(string t) => new() { Text = t, AutoSize = true, Font = Theme.UiBold, Margin = new Padding(3, 12, 3, 4) };
        Control Field(string label, Control c) { var l = new Label { Text = label, Width = 120, Margin = new Padding(3, 6, 3, 3) }; _itemProps.Add(c); return Row(l, c); }

        side.Controls.Add(Head("항목"));
        side.Controls.Add(_list);
        side.Controls.Add(Row(Btn("아이템 추가…", AddItemFromFile), Btn("외곽선 그리기", () => _canvas.DrawingOutline = true)));
        side.Controls.Add(Row(Btn("앞으로", () => MoveZ(+1)), Btn("뒤로", () => MoveZ(-1)), Btn("삭제", DeleteSelected)));
        side.Controls.Add(Head("선택한 항목"));
        side.Controls.Add(new Label { Text = "이름", AutoSize = true });
        side.Controls.Add(_name);
        _itemProps.Add(_name);
        side.Controls.Add(Field("크기 (%)", _scale));
        side.Controls.Add(Field("회전 (°)", _rotation));
        side.Controls.Add(Row(_flip));
        _itemProps.Add(_flip);
        side.Controls.Add(Head("숨기기 보정"));
        side.Controls.Add(Field("투명도 (%)", _opacity));
        side.Controls.Add(Field("가장자리 흐림 (px)", _feather));
        side.Controls.Add(Field("색감 맞춤 (%)", _color));
        side.Controls.Add(Head("확인"));
        side.Controls.Add(_showHit);
        side.Controls.Add(new Label { Text = "판정 확대량은 에디터의 숨은그림 설정에서", AutoSize = true, ForeColor = Theme.Muted, MaximumSize = new Size(260, 0) });
        var ok = new Button { Text = "확인", DialogResult = DialogResult.OK, AutoSize = true };
        var cancel = new Button { Text = "취소", DialogResult = DialogResult.Cancel, AutoSize = true };
        side.Controls.Add(Row(ok, cancel));
        AcceptButton = null;   // Enter는 외곽선 마침에 씀
        CancelButton = cancel;

        _showHit.CheckedChanged += (_, _) => _canvas.ShowHitAreas = _showHit.Checked;
        _name.TextChanged += (_, _) => { if (Apply(it => it with { Name = _name.Text.Trim() })) RefreshListNames(); };
        _scale.ValueChanged += (_, _) => Apply(it => it with { Scale = (double)_scale.Value / 100 });
        _rotation.ValueChanged += (_, _) => Apply(it => it with { Rotation = (double)_rotation.Value });
        _flip.CheckedChanged += (_, _) => Apply(it => it with { FlipX = _flip.Checked });
        _opacity.ValueChanged += (_, _) => Apply(it => it with { Opacity = (double)_opacity.Value / 100 });
        _feather.ValueChanged += (_, _) => Apply(it => it with { Feather = (double)_feather.Value });
        _color.ValueChanged += (_, _) => Apply(it => it with { ColorMatch = (double)_color.Value / 100 });
        return side;
    }

    /// <summary>선택한 항목 속성 → 입력 칸 (입력 칸 이벤트는 잠시 막음)</summary>
    void LoadProps()
    {
        bool has = Sel >= 0 && Sel < Items.Count;
        bool asset = has && !Items[Sel].IsOutline;
        foreach (var c in _itemProps) c.Enabled = c == _name ? has : asset;
        if (!has) return;
        var it = Items[Sel];
        _loading = true;
        if (_name.Text != it.Name) _name.Text = it.Name;
        _scale.Value = Math.Clamp((decimal)Math.Round(it.Scale * 100), _scale.Minimum, _scale.Maximum);
        _rotation.Value = Math.Clamp((decimal)Math.Round(it.Rotation), _rotation.Minimum, _rotation.Maximum);
        _flip.Checked = it.FlipX;
        _opacity.Value = Math.Clamp((decimal)Math.Round(it.Opacity * 100), _opacity.Minimum, _opacity.Maximum);
        _feather.Value = Math.Clamp((decimal)Math.Round(it.Feather), _feather.Minimum, _feather.Maximum);
        _color.Value = Math.Clamp((decimal)Math.Round(it.ColorMatch * 100), _color.Minimum, _color.Maximum);
        _loading = false;
    }

    bool _loading;

    bool Apply(Func<HiddenItem, HiddenItem> change)
    {
        if (_loading || Sel < 0 || Sel >= Items.Count) return false;
        Items[Sel] = change(Items[Sel]);
        _canvas.Invalidate();
        return true;
    }

    void RefreshListNames()
    {
        if (Sel < 0 || Sel >= _list.Items.Count) return;
        _syncing = true;
        var it = Items[Sel];
        _list.Items[Sel] = (it.IsOutline ? "◇ " : "● ") + (string.IsNullOrWhiteSpace(it.Name) ? "(이름 없음)" : it.Name);
        _syncing = false;
    }
}
