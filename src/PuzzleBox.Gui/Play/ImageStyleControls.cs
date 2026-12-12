using PuzzleBox.Core.Imaging;

namespace PuzzleBox.Gui.Play;

/// <summary>
/// 그림 방식 고르기 (회전 · 슬라이딩): 원본 / 양자화 + 양자화 블럭 수(가로) · 색 수.
/// 플레이 화면 설정 줄과 에디터에 같은 모양으로 넣음 (target에 라벨 · 컨트롤을 차례로 추가)
/// </summary>
public sealed class ImageStyleControls
{
    readonly ComboBox _style = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 76, Margin = new Padding(2, 3, 4, 0) };
    readonly ComboBox _size = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 56, Margin = new Padding(2, 3, 4, 0) };
    readonly NumericUpDown _colors = new() { Minimum = BlockQuantizer.MinColors, Maximum = BlockQuantizer.MaxColors, Width = 48, Margin = new Padding(2, 3, 4, 0) };

    /// <summary>값이 바뀜 (사용자가 고름)</summary>
    public event Action? Changed;

    public ImageStyleControls(Control.ControlCollection target)
    {
        _style.Items.AddRange(["원본", "양자화"]);
        foreach (int n in BlockQuantizer.Sizes) _size.Items.Add(n);
        target.Add(Caption("그림"));
        target.Add(_style);
        target.Add(Caption("블럭"));
        target.Add(_size);
        target.Add(Caption("색"));
        target.Add(_colors);
        Show(ImageStyle.Original, 32, 8);
        _style.SelectedIndexChanged += (_, _) => { UpdateEnabled(); Changed?.Invoke(); };
        _size.SelectedIndexChanged += (_, _) => Changed?.Invoke();
        _colors.ValueChanged += (_, _) => Changed?.Invoke();
    }

    static Label Caption(string text) => new() { Text = text, AutoSize = true, Margin = new Padding(6, 7, 2, 0) };

    void UpdateEnabled() => _size.Enabled = _colors.Enabled = _style.SelectedIndex == (int)ImageStyle.Quantized;

    public void Show(ImageStyle style, int size, int colors)
    {
        _style.SelectedIndex = (int)style;
        int best = 0;
        for (int i = 0; i < BlockQuantizer.Sizes.Length; i++)
            if (Math.Abs(BlockQuantizer.Sizes[i] - size) < Math.Abs(BlockQuantizer.Sizes[best] - size)) best = i;
        _size.SelectedIndex = best;
        _colors.Value = Math.Clamp(colors, BlockQuantizer.MinColors, BlockQuantizer.MaxColors);
        UpdateEnabled();
    }

    public ImageStyle Style => (ImageStyle)Math.Max(0, _style.SelectedIndex);
    public int Size => _size.SelectedItem is int n ? n : 32;
    public int Colors => (int)_colors.Value;
}
