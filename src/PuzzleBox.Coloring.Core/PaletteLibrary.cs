using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Unicode;
using PuzzleBox.Core.Storage;

namespace PuzzleBox.Coloring;

/// <summary>이름 붙은 팔레트. BuiltIn: 기본 제공 (지우거나 고칠 수 없음)</summary>
public sealed record NamedPalette(string Name, IReadOnlyList<uint> Colors, bool BuiltIn = false);

/// <summary>
/// 팔레트 목록: 기본 제공 팔레트 + 사용자 팔레트 (추가 · 삭제 · 색 고치기).
/// 사용자 팔레트와 마지막으로 고른 팔레트 이름만 JSON으로 저장 (파일 읽고 쓰기는 화면 쪽)
/// </summary>
public sealed class PaletteLibrary
{
    public const int MaxNameLength = 30, MaxUserPalettes = 100;

    public static readonly IReadOnlyList<NamedPalette> Presets =
    [
        new("기본 24색", ColorPalette.Defaults, true),
        new("파스텔", Hex("#FFD1DC #FFB3BA #FFDFBA #FFFFBA #E2F0CB #BAFFC9 #B5EAD7 #BAE1FF #C7CEEA #D5C6E0 #F3E5F5 #FFFFFF #EDE7E3 #CFCFCF"), true),
        new("비비드", Hex("#FF1744 #FF9100 #FFEA00 #76FF03 #00E676 #1DE9B6 #00B0FF #2979FF #651FFF #D500F9 #F50057 #000000 #FFFFFF"), true),
        new("자연", Hex("#1B5E20 #2E7D32 #558B2F #9CCC65 #C5E1A5 #827717 #5D4037 #795548 #A1887F #D7CCC8 #FBC02D #FFF176 #81D4FA #0277BD"), true),
        new("피부 · 머리", Hex("#FFE0CC #FFD1B3 #F5C6A5 #E8B08C #D49A6A #B07850 #8D5524 #5C3A1E #2B1B10 #3B2F2F #6A4E42 #A0522D #E6BE8A #F0E68C #000000"), true),
        new("하늘 · 바다", Hex("#E1F5FE #B3E5FC #81D4FA #4FC3F7 #29B6F6 #0288D1 #01579B #E0F7FA #80DEEA #26C6DA #00838F #004D40 #FFFFFF #CFD8DC"), true),
        new("따뜻한 색", Hex("#FFF3E0 #FFE0B2 #FFCC80 #FFB74D #FF9800 #F57C00 #E65100 #FFCDD2 #EF9A9A #E57373 #E53935 #B71C1C #FFF59D #FBC02D"), true),
        new("차가운 색", Hex("#E8EAF6 #C5CAE9 #9FA8DA #5C6BC0 #3949AB #1A237E #EDE7F6 #B39DDB #7E57C2 #4527A0 #E0F2F1 #80CBC4 #26A69A #00695C"), true),
        new("흑백", Hex("#000000 #212121 #424242 #616161 #757575 #9E9E9E #BDBDBD #E0E0E0 #EEEEEE #FFFFFF"), true),
    ];

    readonly List<NamedPalette> _user = new();

    /// <summary>기본 제공 다음에 사용자 팔레트</summary>
    public IReadOnlyList<NamedPalette> All => Presets.Concat(_user).ToList();
    public IReadOnlyList<NamedPalette> User => _user;
    /// <summary>마지막으로 고른 팔레트 이름</summary>
    public string Selected { get; set; } = Presets[0].Name;

    public NamedPalette? Find(string name) => All.FirstOrDefault(p => p.Name == name);

    /// <summary>마지막으로 고른 팔레트 (없어졌으면 기본)</summary>
    public NamedPalette Current => Find(Selected) ?? Presets[0];

    /// <summary>이름 다듬기 (앞뒤 공백, 길이). 쓸 수 없으면 null</summary>
    public static string? CleanName(string? name)
    {
        name = name?.Trim();
        if (string.IsNullOrEmpty(name)) return null;
        return name.Length > MaxNameLength ? name[..MaxNameLength] : name;
    }

    /// <summary>사용자 팔레트 추가. 이름이 비었거나 이미 있거나 가득 찼으면 false</summary>
    public bool Add(string name, IEnumerable<uint> colors)
    {
        var clean = CleanName(name);
        if (clean == null || Find(clean) != null || _user.Count >= MaxUserPalettes) return false;
        _user.Add(new NamedPalette(clean, new ColorPalette(colors).Colors.ToList()));
        return true;
    }

    /// <summary>사용자 팔레트 삭제 (기본 제공은 안 됨)</summary>
    public bool Remove(string name)
    {
        int i = _user.FindIndex(p => p.Name == name);
        if (i < 0) return false;
        _user.RemoveAt(i);
        if (Selected == name) Selected = Presets[0].Name;
        return true;
    }

    /// <summary>사용자 팔레트의 색 바꾸기 (기본 제공은 안 됨)</summary>
    public bool Update(string name, IEnumerable<uint> colors)
    {
        int i = _user.FindIndex(p => p.Name == name);
        if (i < 0) return false;
        _user[i] = _user[i] with { Colors = new ColorPalette(colors).Colors.ToList() };
        return true;
    }

    /// <summary>"내 팔레트", "내 팔레트 2" … 처럼 안 쓴 이름</summary>
    public string NewName(string baseName = "내 팔레트")
    {
        if (Find(baseName) == null) return baseName;
        for (int n = 2; ; n++) if (Find($"{baseName} {n}") == null) return $"{baseName} {n}";
    }

    /// <summary>파일을 열어 봐도 한글 이름이 보이게</summary>
    static readonly JsonSerializerOptions Json = new(PuzzleJson.Options) { Encoder = JavaScriptEncoder.Create(UnicodeRanges.All) };

    sealed record Entry(string Name, string[] Colors);
    sealed record FileData(string? Selected, List<Entry>? Palettes);

    public string ToJson() => JsonSerializer.Serialize(
        new FileData(Selected, _user.Select(p => new Entry(p.Name, p.Colors.Select(ColorPalette.ToHex).ToArray())).ToList()), Json);

    /// <summary>저장된 목록 (형식이 다르면 기본 제공만)</summary>
    public static PaletteLibrary FromJson(string? json)
    {
        var lib = new PaletteLibrary();
        if (string.IsNullOrWhiteSpace(json)) return lib;
        try
        {
            var data = JsonSerializer.Deserialize<FileData>(json, Json);
            foreach (var e in data?.Palettes ?? [])
                if (e?.Colors != null) lib.Add(e.Name, ColorPalette.FromHex(e.Colors).Colors);
            if (data?.Selected is { } s && lib.Find(s) != null) lib.Selected = s;
        }
        catch (JsonException) { }
        return lib;
    }

    static uint[] Hex(string list) => list.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(h => ColorPalette.ParseHex(h)!.Value).ToArray();
}
