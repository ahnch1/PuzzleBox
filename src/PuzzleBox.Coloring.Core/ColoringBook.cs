using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace PuzzleBox.Coloring;

/// <summary>
/// 도안집: zip 파일 안의 이미지들 (하위 폴더 포함, 이름 순 — 숫자는 크기 순).
/// zip은 읽을 때마다 잠깐 열고 닫는다 (파일을 잠그지 않음).
/// 도안마다 같은 퍼즐 Id (zip 경로 + 항목 이름) → 진행 파일이 도안마다 따로 이어짐
/// </summary>
public sealed partial class ColoringBook
{
    public static readonly string[] ImageExtensions = [".png", ".jpg", ".jpeg", ".bmp", ".gif"];
    /// <summary>이보다 큰 항목은 건너뜀 (압축 폭탄 방지)</summary>
    const long MaxEntryBytes = 64L * 1024 * 1024;

    public string FilePath { get; }
    public IReadOnlyList<string> Entries { get; }
    public string Title => Path.GetFileNameWithoutExtension(FilePath);

    ColoringBook(string path, IReadOnlyList<string> entries) { FilePath = path; Entries = entries; }

    public static bool IsImage(string name) => ImageExtensions.Contains(Path.GetExtension(name).ToLowerInvariant());
    public static bool IsZip(string name) => Path.GetExtension(name).Equals(".zip", StringComparison.OrdinalIgnoreCase);

    /// <summary>zip 열기 (이미지 목록만 읽음). zip이 아니면 InvalidDataException</summary>
    public static ColoringBook Open(string zipPath)
    {
        var full = Path.GetFullPath(zipPath);
        using var zip = ZipFile.OpenRead(full);
        var names = zip.Entries
            .Where(e => e.Length > 0 && e.Length <= MaxEntryBytes && IsImage(e.FullName)
                        && !e.FullName.StartsWith("__MACOSX/", StringComparison.Ordinal) && !Path.GetFileName(e.FullName).StartsWith("._", StringComparison.Ordinal))
            .Select(e => e.FullName)
            .OrderBy(NaturalKey, StringComparer.OrdinalIgnoreCase)
            .ToList();
        return new ColoringBook(full, names);
    }

    public int Count => Entries.Count;

    public byte[] Read(int index)
    {
        using var zip = ZipFile.OpenRead(FilePath);
        var entry = zip.GetEntry(Entries[index]) ?? throw new FileNotFoundException("zip 안에 도안이 없습니다.", Entries[index]);
        using var s = entry.Open();
        using var ms = new MemoryStream((int)Math.Min(entry.Length, MaxEntryBytes));
        s.CopyTo(ms);
        return ms.ToArray();
    }

    public string TitleOf(int index) => Path.GetFileNameWithoutExtension(Entries[index]);

    public Guid IdOf(int index) => StableId($"zip|{FilePath.ToLowerInvariant()}|{Entries[index]}");

    /// <summary>이미지 파일 하나의 퍼즐 Id</summary>
    public static Guid IdOfFile(string path) => StableId($"file|{Path.GetFullPath(path).ToLowerInvariant()}");

    /// <summary>같은 문자열 → 같은 Id</summary>
    public static Guid StableId(string key) => new(MD5.HashData(Encoding.UTF8.GetBytes(key)));

    /// <summary>숫자 부분을 자리 맞춤 (page2 &lt; page10)</summary>
    static string NaturalKey(string name) => Digits().Replace(name, m => m.Value.PadLeft(10, '0'));

    [GeneratedRegex(@"\d+")]
    private static partial Regex Digits();
}
