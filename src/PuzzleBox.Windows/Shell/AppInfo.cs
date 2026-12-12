namespace PuzzleBox.Windows.Shell;

/// <summary>프로그램 이름 · 버전 · 아이콘 (Gui의 AppBranding과 같은 값)</summary>
public static class AppInfo
{
    public static string Version => AppBranding.Version;
    public static string Title => AppBranding.Title;

    /// <summary>exe에 넣은 아이콘 (app.ico, 여러 크기) 읽기</summary>
    public static Icon? LoadIcon()
    {
        using var s = typeof(AppInfo).Assembly.GetManifestResourceStream("PuzzleBox.Windows.app.ico");
        return s == null ? null : new Icon(s);
    }
}
