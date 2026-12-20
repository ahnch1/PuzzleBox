using System.Drawing.Drawing2D;

namespace PuzzleBox.Minesweeper.Gui;

/// <summary>
/// 지뢰찾기 네온 아이콘 (Icons/*.png, 리소스로 포함, 원본: doc/minesweeper_neon_icons): 숫자 1~8 · 깃발 · 지뢰.
/// 화면 칸 크기로 줄인 것을 캐시 (크기가 바뀌면 다시 만듦: 확대 · 축소할 때)
/// </summary>
public static class MinesIcons
{
    public const int Flag = 9, Bomb = 10;   // 0은 없음, 1~8은 숫자
    static Bitmap?[]? _source;
    static readonly Bitmap?[] _scaled = new Bitmap?[11];
    static int _size;

    static Bitmap? Load(string name)
    {
        var asm = typeof(MinesIcons).Assembly;
        using var s = asm.GetManifestResourceStream($"PuzzleBox.Minesweeper.Gui.Icons.{name}.png");
        if (s == null) return null;
        using var img = Image.FromStream(s);
        return new Bitmap(img);
    }

    /// <summary>아이콘 (size × size 화면 픽셀). 리소스가 없으면 null (그때는 그림으로 대신)</summary>
    public static Bitmap? Get(int kind, int size)
    {
        _source ??= Enumerable.Range(0, 11).Select(k => k is >= 1 and <= 8 ? Load(k.ToString()) : k == Flag ? Load("flag") : k == Bomb ? Load("bomb") : null).ToArray();
        if (size < 4 || _source[kind] is not { } src) return null;
        if (size != _size)
        {
            for (int i = 0; i < _scaled.Length; i++) { _scaled[i]?.Dispose(); _scaled[i] = null; }
            _size = size;
        }
        return _scaled[kind] ??= Scale(src, size);
    }

    static Bitmap Scale(Bitmap src, int size)
    {
        var bmp = new Bitmap(size, size, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
        using var g = Graphics.FromImage(bmp);
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.DrawImage(src, new Rectangle(0, 0, size, size));
        return bmp;
    }
}
