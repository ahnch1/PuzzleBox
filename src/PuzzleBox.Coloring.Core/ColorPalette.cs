using System.Globalization;

namespace PuzzleBox.Coloring;

/// <summary>팔레트: ARGB 색 목록 (불투명). 추가 · 삭제 · 교체, 저장은 "#RRGGBB" 문자열</summary>
public sealed class ColorPalette
{
    public const int MaxColors = 64;

    /// <summary>기본 24색</summary>
    public static readonly IReadOnlyList<uint> Defaults =
    [
        0xFF000000, 0xFF5A5A5A, 0xFFA0A0A0, 0xFFFFFFFF,
        0xFFE53935, 0xFF8E1B1B, 0xFFFB8C00, 0xFFFDD835,
        0xFFFFF59D, 0xFFC0CA33, 0xFF43A047, 0xFF1B5E20,
        0xFF00897B, 0xFF4FC3F7, 0xFF1E88E5, 0xFF1A237E,
        0xFF8E24AA, 0xFFB39DDB, 0xFFEC407A, 0xFFF8BBD0,
        0xFF795548, 0xFFD7B98E, 0xFFFFCCAA, 0xFFF5F0DC,
    ];

    readonly List<uint> _colors;

    public ColorPalette(IEnumerable<uint>? colors = null)
    {
        _colors = (colors ?? Defaults).Select(Opaque).Take(MaxColors).ToList();
        if (_colors.Count == 0) _colors.AddRange(Defaults);
    }

    public IReadOnlyList<uint> Colors => _colors;
    public int Count => _colors.Count;
    public uint this[int index] => _colors[Math.Clamp(index, 0, _colors.Count - 1)];

    public ColorPalette Clone() => new(_colors);

    /// <summary>끝에 추가. 가득 찼으면 false</summary>
    public bool Add(uint color)
    {
        if (_colors.Count >= MaxColors) return false;
        _colors.Add(Opaque(color));
        return true;
    }

    /// <summary>삭제 (마지막 한 색은 남김)</summary>
    public bool RemoveAt(int index)
    {
        if (_colors.Count <= 1 || index < 0 || index >= _colors.Count) return false;
        _colors.RemoveAt(index);
        return true;
    }

    public bool Replace(int index, uint color)
    {
        if (index < 0 || index >= _colors.Count) return false;
        _colors[index] = Opaque(color);
        return true;
    }

    public void Reset() => Set(Defaults);

    /// <summary>색을 통째로 바꿈 (팔레트 고르기). 비었으면 기본 색</summary>
    public void Set(IEnumerable<uint> colors)
    {
        var list = colors.Select(Opaque).Take(MaxColors).ToList();
        _colors.Clear();
        _colors.AddRange(list.Count > 0 ? list : Defaults);
    }

    public string[] ToHex() => _colors.Select(ToHex).ToArray();

    public static ColorPalette FromHex(IEnumerable<string>? hex) =>
        new(hex?.Select(ParseHex).Where(c => c != null).Select(c => c!.Value));

    static uint Opaque(uint c) => c | 0xFF000000;

    public static string ToHex(uint c) => $"#{c & 0xFFFFFF:X6}";

    /// <summary>"#RRGGBB" → 불투명 ARGB (형식이 다르면 null)</summary>
    public static uint? ParseHex(string? s)
    {
        if (string.IsNullOrWhiteSpace(s)) return null;
        s = s.Trim().TrimStart('#');
        return s.Length == 6 && uint.TryParse(s, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var v) ? v | 0xFF000000 : null;
    }
}
