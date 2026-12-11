namespace PuzzleBox.Windows.Shell;

/// <summary>
/// exe 옆 폴더 구성
///   setting\  공유 설정 (빌드 때 솔루션 루트의 setting 복사)
///   puzzles\  만든 퍼즐 파일 (.pzbx, 에디터 기본 저장 폴더)
///   saves\    진행 파일 (퍼즐 Id별 .pzsave, 실행 중 생성)
///   logs\     오류 기록
/// </summary>
public static class AppPaths
{
    public static string BaseDir => AppContext.BaseDirectory;
    public static string SettingDir => Path.Combine(BaseDir, "setting");
    public static string PuzzleDir => Path.Combine(BaseDir, "puzzles");
    public static string SaveDir => Path.Combine(BaseDir, "saves");
    public static string LogDir => Path.Combine(BaseDir, "logs");

    public static string ProgressPath(Guid puzzleId) => Path.Combine(SaveDir, puzzleId.ToString("N") + Core.Storage.ProgressFile.Extension);
}
