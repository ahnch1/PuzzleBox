using System.Reflection;

namespace PuzzleBox.Windows.Shell;

/// <summary>프로그램 이름 · 버전 (버전은 Directory.Build.props의 InformationalVersion)</summary>
public static class AppInfo
{
    public static string Version { get; } =
        typeof(AppInfo).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "";

    public static string Title => $"PuzzleBox {Version}";
}
