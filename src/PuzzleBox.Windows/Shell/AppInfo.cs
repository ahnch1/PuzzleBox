using System.Reflection;

namespace PuzzleBox.Windows.Shell;

/// <summary>프로그램 이름 · 버전 · 아이콘 (Gui의 AppBranding과 같은 값)</summary>
public static class AppInfo
{
    public static string Version => AppBranding.Version;
    public static string Title => AppBranding.Title;

    /// <summary>빌드한 날짜 · 시각 (csproj의 AssemblyMetadata "BuildDate")</summary>
    public static string BuildDate { get; } =
        typeof(AppInfo).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().FirstOrDefault(a => a.Key == "BuildDate")?.Value ?? "";

    /// <summary>exe에 넣은 아이콘 (여러 크기) 읽기: "app.ico" 프로그램, "editor.ico" 퍼즐 만들기</summary>
    public static Icon? LoadIcon(string name = "app.ico")
    {
        using var s = typeof(AppInfo).Assembly.GetManifestResourceStream("PuzzleBox.Windows." + name);
        return s == null ? null : new Icon(s);
    }
}
