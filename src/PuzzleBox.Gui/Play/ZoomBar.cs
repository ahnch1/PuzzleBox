namespace PuzzleBox.Gui.Play;

/// <summary>
/// 판 오른쪽 위 구석의 확대 막대: [－] 배율 [＋] [맞춤] ☐ 비율 고정.
/// 비율 고정을 켜면 버튼 · 휠로 확대가 바뀌지 않음 (ZoomFrame.Locked).
/// </summary>
public sealed class ZoomBar : FlowLayoutPanel
{
    readonly ZoomFrame _frame;
    readonly Action _refocus;
    readonly Button _out, _in, _fit;
    readonly Label _percent;
    readonly CheckBox _lock;

    /// <param name="refocus">버튼을 누른 뒤 입력 포커스를 판에 돌려줌 (방향키 퍼즐)</param>
    public ZoomBar(ZoomFrame frame, Action refocus)
    {
        _frame = frame;
        _refocus = refocus;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        WrapContents = false;
        Padding = new Padding(4, 2, 6, 2);
        BackColor = Color.White;
        BorderStyle = BorderStyle.FixedSingle;
        Font = Theme.UiFont;

        _out = Small("－", "축소 (Ctrl+-)", () => _frame.ZoomBy(1 / ZoomFrame.Step));
        _percent = new Label { AutoSize = false, Width = 46, Height = 24, TextAlign = ContentAlignment.MiddleCenter, Margin = new Padding(0, 1, 0, 0) };
        Controls.Add(_percent);
        _in = Small("＋", "확대 (Ctrl++)", () => _frame.ZoomBy(ZoomFrame.Step));
        _fit = Small("맞춤", "화면에 맞춤 (Ctrl+0)", _frame.Fit);
        _fit.Width = 44;
        _lock = new CheckBox { Text = "비율 고정", AutoSize = true, Margin = new Padding(8, 4, 0, 0) };
        _lock.CheckedChanged += (_, _) => { _frame.Locked = _lock.Checked; _refocus(); };
        Controls.Add(_lock);
        var tip = new ToolTip();
        tip.SetToolTip(_lock, "켜면 휠 · 버튼으로 확대 비율이 바뀌지 않습니다 (잘못 건드려 확대되는 것 막기)");
        tip.SetToolTip(_percent, "확대 비율 (휠: 확대 · 축소)");

        _frame.ZoomChanged += UpdateState;
        UpdateState();
    }

    Button Small(string text, string tip, Action click)
    {
        var b = new Button { Text = text, Width = 28, Height = 24, Margin = new Padding(1, 1, 1, 0), FlatStyle = FlatStyle.Flat, TabStop = false };
        b.FlatAppearance.BorderColor = Color.FromArgb(200, 200, 215);
        b.Click += (_, _) => { click(); _refocus(); };
        new ToolTip().SetToolTip(b, tip);
        Controls.Add(b);
        return b;
    }

    void UpdateState()
    {
        double z = _frame.Zoom;
        bool free = !_frame.Locked;
        _percent.Text = $"{z * 100:0}%";
        _out.Enabled = free && z > 1.001;
        _in.Enabled = free && z < _frame.MaxZoom - 0.001;
        _fit.Enabled = free && z > 1.001;
        if (_lock.Checked != _frame.Locked) _lock.Checked = _frame.Locked;
    }
}
