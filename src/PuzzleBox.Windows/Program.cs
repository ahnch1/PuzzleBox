using PuzzleBox.Windows.Shell;

namespace PuzzleBox.Windows;

internal static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        Application.ThreadException += (_, e) => ReportUnhandled(e.Exception);
        AppBranding.Icon = AppInfo.LoadIcon();
        AppBranding.EditorIcon = AppInfo.LoadIcon("editor.ico");
        var main = new MainForm(ModuleCatalog.Discover());
        if (args.Length > 0) main.Shown += (_, _) => main.OpenPuzzleFile(args[0]);
        Application.Run(main);
    }

    /// <summary>처리되지 않은 오류: 알리고 전체 내용은 exe 옆 logs\error.log에 덧붙임</summary>
    static void ReportUnhandled(Exception ex)
    {
        try
        {
            Directory.CreateDirectory(AppPaths.LogDir);
            File.AppendAllText(Path.Combine(AppPaths.LogDir, "error.log"),
                $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {AppInfo.Title}{Environment.NewLine}{ex}{Environment.NewLine}{Environment.NewLine}");
        }
        catch (IOException) { }
        MessageBox.Show($"처리되지 않은 오류: {ex.Message}\n(자세한 내용 logs\\error.log)", AppInfo.Title, MessageBoxButtons.OK, MessageBoxIcon.Error);
    }
}
