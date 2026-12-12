using System.Reflection;

namespace PuzzleBox.Gui;

/// <summary>
/// 프로그램 이름 · 버전 · 아이콘: 모든 창의 제목 표시줄에 같게.
/// 버전은 Directory.Build.props의 InformationalVersion, 아이콘은 셸이 시작할 때 넣어 줌
/// (PuzzleBox.Windows/app.ico: 프로그램, editor.ico: 퍼즐 만들기 창들)
/// </summary>
public static class AppBranding
{
    public static string Version { get; } =
        typeof(AppBranding).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "";

    /// <summary>예: "PuzzleBox v0.1"</summary>
    public static string Title => $"PuzzleBox v{Version}";

    /// <summary>프로그램 아이콘 (셸이 설정. 없으면 기본 아이콘)</summary>
    public static Icon? Icon { get; set; }
    /// <summary>퍼즐 만들기(에디터)와 그 안에서 여는 창의 아이콘 (없으면 프로그램 아이콘)</summary>
    public static Icon? EditorIcon { get; set; }

    /// <summary>창에 아이콘과 제목 ("창 이름 - PuzzleBox v0.1", name이 없으면 프로그램 제목만). editor면 에디터 아이콘</summary>
    public static void Apply(Form form, string? name = null, bool editor = false)
    {
        if ((editor ? EditorIcon ?? Icon : Icon) is { } icon) form.Icon = icon;
        form.Text = string.IsNullOrEmpty(name) ? Title : $"{name} - {Title}";
    }
}
