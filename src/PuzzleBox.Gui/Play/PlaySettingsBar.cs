namespace PuzzleBox.Gui.Play;

/// <summary>
/// 플레이 화면 맨 위 설정 줄 (회전 · 슬라이딩 …): 크기 같은 판 설정과 '새 퍼즐' 버튼.
/// 고른 값은 '새 퍼즐'을 누를 때 판에 반영 (PlayPageBase: 퍼즐 파일 설정과 다르면 파일에도 저장할지 물어봄).
/// 창이 좁으면 다음 줄로 넘어감.
/// </summary>
public sealed class PlaySettingsBar : FlowLayoutPanel
{
    public PlaySettingsBar()
    {
        Dock = DockStyle.Top;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        MinimumSize = new Size(0, 38);
        Padding = new Padding(8, 6, 8, 4);
        WrapContents = true;
        BackColor = Color.White;
        Font = Theme.UiFont;
    }

    Label Caption(string text) => new()
    {
        Text = text, AutoSize = true, Margin = new Padding(6, 7, 2, 0),
    };

    /// <summary>숫자 고르기 (min~max)</summary>
    public ComboBox AddChoice(string label, int min, int max, int value, Func<int, string>? format = null)
    {
        if (!string.IsNullOrEmpty(label)) Controls.Add(Caption(label));
        var combo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 64, Margin = new Padding(2, 3, 4, 0) };
        for (int n = min; n <= max; n++) combo.Items.Add(new Choice(n, format?.Invoke(n) ?? n.ToString()));
        Select(combo, value);
        Controls.Add(combo);
        return combo;
    }

    /// <summary>숫자 입력 (min~max, step 단위로 증감)</summary>
    public NumericUpDown AddNumber(string label, int min, int max, int value, int step = 1)
    {
        if (!string.IsNullOrEmpty(label)) Controls.Add(Caption(label));
        var num = new NumericUpDown { Minimum = min, Maximum = max, Increment = step, Width = 64, Margin = new Padding(2, 3, 4, 0) };
        num.Value = Math.Clamp(value, min, max);
        Controls.Add(num);
        return num;
    }

    public CheckBox AddCheck(string text, bool value)
    {
        var check = new CheckBox { Text = text, Checked = value, AutoSize = true, Margin = new Padding(12, 6, 4, 0) };
        Controls.Add(check);
        return check;
    }

    public Button AddButton(string text, Action click)
    {
        var button = new Button { Text = text, AutoSize = true, Margin = new Padding(12, 1, 4, 0), Font = Theme.UiBold };
        button.Click += (_, _) => click();
        Controls.Add(button);
        return button;
    }

    /// <summary>고른 숫자</summary>
    public static int Value(ComboBox combo) => combo.SelectedItem is Choice c ? c.Value : 0;

    /// <summary>숫자 선택 (범위 밖이면 가장 가까운 값)</summary>
    public static void Select(ComboBox combo, int value)
    {
        int best = -1;
        for (int i = 0; i < combo.Items.Count; i++)
            if (best < 0 || Math.Abs(((Choice)combo.Items[i]!).Value - value) < Math.Abs(((Choice)combo.Items[best]!).Value - value)) best = i;
        combo.SelectedIndex = best;
    }

    sealed record Choice(int Value, string Text)
    {
        public override string ToString() => Text;
    }
}
