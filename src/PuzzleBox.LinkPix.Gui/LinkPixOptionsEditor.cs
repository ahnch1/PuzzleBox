using System.Text.Json.Nodes;
using PuzzleBox.Core;
using PuzzleBox.Core.Grid;
using PuzzleBox.Core.Model;
using PuzzleBox.Gui.Editor;

namespace PuzzleBox.LinkPix.Gui;

/// <summary>
/// 에디터 안의 같은 값 연결 설정 (기획서 3.5): 크기, 색 수, 경로 최대 길이. 퍼즐 파일에는 설정만 저장.
/// 미리보기는 예시 시드로 만든 퍼즐 (실제 경로는 플레이할 때 판 시드로 만듦). 그림은 답안(없으면 원본)
/// </summary>
public sealed class LinkPixOptionsEditor : ModeOptionsEditor
{
    readonly ComboBox _size = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 90 };
    readonly NumericUpDown _colors = new() { Minimum = LinkPixOptions.MinColors, Maximum = LinkPixOptions.MaxColors, Value = 3, Width = 60 };
    readonly NumericUpDown _maxLen = new() { Minimum = LinkPixOptions.MinLength, Maximum = LinkPixOptions.MaxLengthLimit, Value = 8, Width = 60 };
    readonly PictureBox _preview = new() { Size = new Size(250, 250), SizeMode = PictureBoxSizeMode.Zoom, BackColor = Color.White };
    readonly Label _status = new() { AutoSize = true, MaximumSize = new Size(260, 0) };
    ImagePreset _preset = ImagePreset.Square;
    LinkPixPuzzle? _puzzle;
    Color[] _palette = [];
    bool _unique, _loading;
    ulong _seed = 1;   // 미리보기용 예시 시드 (저장하지 않음)

    public LinkPixOptionsEditor()
    {
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        foreach (int n in LinkPixOptions.Sizes) _size.Items.Add($"가로 {n}칸");
        _size.SelectedIndex = 1;
        var flow = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, Dock = DockStyle.Fill };
        Control Row(string text, Control c)
        {
            var f = new FlowLayoutPanel { AutoSize = true, Margin = Padding.Empty };
            f.Controls.Add(new Label { Text = text, Width = 110, Margin = new Padding(3, 6, 3, 3) });
            f.Controls.Add(c);
            return f;
        }
        var again = new Button { Text = "다른 예시 보기", AutoSize = true };
        again.Click += (_, _) => { _seed = SeededRandom.NewSeed(); Build(); };
        flow.Controls.AddRange([Row("크기", _size), Row("색 수", _colors), Row("경로 최대 길이", _maxLen), again, _preview, _status]);
        Controls.Add(flow);
        _size.SelectedIndexChanged += (_, _) => OptionChanged();
        _colors.ValueChanged += (_, _) => OptionChanged();
        _maxLen.ValueChanged += (_, _) => OptionChanged();
        VisibleChanged += (_, _) => { if (Visible && _puzzle == null) Build(); };
    }

    void OptionChanged()
    {
        if (_loading) return;
        Build();
        OnChanged();
    }

    int Columns => LinkPixOptions.Sizes[Math.Max(0, _size.SelectedIndex)];
    LinkPixOptions Current => new(Columns, (int)_colors.Value, (int)_maxLen.Value);
    GridSize Grid => new(Columns, LinkPixOptions.RowsFor(Columns, _preset.Width, _preset.Height));

    void Build()
    {
        using var image = AnswerProvider?.Invoke() ?? ImageProvider?.Invoke();
        if (image == null) { _puzzle = null; _status.Text = "이미지를 불러오면 만듭니다"; return; }
        Cursor = Cursors.WaitCursor;
        try
        {
            var r = LinkPixBuilder.Build(image, Current, _seed);
            (_puzzle, _palette, _unique) = (r.Puzzle, r.Palette, r.Unique);
        }
        finally { Cursor = Cursors.Default; }
        ShowResult();
    }

    void ShowResult()
    {
        if (_puzzle == null) return;
        _preview.Image?.Dispose();
        _preview.Image = Render(_puzzle, _palette);
        int ones = _puzzle.Paths.Count(p => p.Length == 1);
        _status.Text = $"미리보기 (예시): {_puzzle.Grid.Columns}×{_puzzle.Grid.Rows}, 경로 {_puzzle.Paths.Count}개 (1칸 {ones}개), 색 {_palette.Length}가지\n" +
            (_unique ? "✓ 해가 하나" : "✗ 해가 하나인지 확인하지 못함: 크기나 길이를 바꾸세요") +
            "\n경로는 플레이할 때마다 새로 만들어집니다";
        _status.ForeColor = _unique ? Color.FromArgb(39, 174, 96) : Color.FromArgb(192, 57, 43);
    }

    /// <summary>미리보기: 픽셀 그림 + 경로 끝 숫자</summary>
    static Bitmap Render(LinkPixPuzzle p, Color[] palette)
    {
        int s = Math.Max(8, 500 / Math.Max(p.Grid.Columns, p.Grid.Rows));
        var bmp = new Bitmap(p.Grid.Columns * s, p.Grid.Rows * s);
        using var g = Graphics.FromImage(bmp);
        using var font = new Font("Segoe UI", s * 0.5f, FontStyle.Bold, GraphicsUnit.Pixel);
        using var fmt = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        for (int i = 0; i < p.Grid.Count; i++)
        {
            var (c, r) = p.Grid.CellOf(i);
            using var b = new SolidBrush(palette[p.Colors[i]]);
            g.FillRectangle(b, c * s, r * s, s, s);
        }
        foreach (var (cell, clue) in p.Clues)
        {
            var (c, r) = p.Grid.CellOf(cell);
            var bg = palette[clue.Color];
            var ink = 0.299 * bg.R + 0.587 * bg.G + 0.114 * bg.B > 150 ? Brushes.Black : Brushes.White;
            g.DrawString(clue.Number.ToString(), font, ink, new RectangleF(c * s, r * s, s, s), fmt);
        }
        return bmp;
    }

    public override void SetImageSize(ImagePreset preset)
    {
        _preset = preset;
        if (!_loading && _puzzle != null && _puzzle.Grid != Grid) Build();   // 칸 수가 바뀔 때만 미리보기 다시 만듦
    }

    public override void LoadOptions(JsonObject data)
    {
        _loading = true;
        var o = LinkPixOptions.FromJson(data);
        _size.SelectedIndex = Math.Max(0, Array.IndexOf(LinkPixOptions.Sizes, o.Columns));
        _colors.Value = o.Colors;
        _maxLen.Value = o.MaxLength;
        _loading = false;
        _puzzle = null;
        if (Visible) Build();   // 보이지 않으면 처음 보일 때 미리보기
    }

    public override JsonObject SaveOptions() => Current.ToJson();

    public override GridSize? PreviewGrid => Grid;
}
