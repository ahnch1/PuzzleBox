using System.Text;

namespace PuzzleBox.Coloring.Gui;

/// <summary>사용자 팔레트 파일: exe 옆 setting\coloring\palettes.json (프로그램 전체에서 하나)</summary>
static class PaletteStore
{
    public static string FilePath => Path.Combine(AppContext.BaseDirectory, "setting", "coloring", "palettes.json");

    static PaletteLibrary? _library;

    public static PaletteLibrary Library => _library ??= Load();

    static PaletteLibrary Load()
    {
        try { return PaletteLibrary.FromJson(File.Exists(FilePath) ? File.ReadAllText(FilePath) : null); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return new PaletteLibrary(); }
    }

    /// <summary>저장 (실패하면 이유, 성공하면 null)</summary>
    public static string? Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            string temp = FilePath + ".tmp";   // 쓰다 끊겨도 원래 파일은 그대로
            File.WriteAllText(temp, Library.ToJson(), Encoding.UTF8);
            File.Move(temp, FilePath, overwrite: true);
            return null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return e.Message; }
    }
}
