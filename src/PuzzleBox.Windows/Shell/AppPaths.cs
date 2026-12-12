namespace PuzzleBox.Windows.Shell;

/// <summary>
/// exe 옆 폴더 구성
///   setting\  공유 설정 (빌드 때 솔루션 루트의 setting 복사)
///   puzzles\  만든 퍼즐 파일 (.pzbx, 에디터 기본 저장 폴더)
///   saves\    진행 파일 (퍼즐 Id + 퍼즐 종류별 .pzsave, 실행 중 생성)
///   logs\     오류 기록
/// </summary>
public static class AppPaths
{
    public static string BaseDir => AppContext.BaseDirectory;
    public static string SettingDir => Path.Combine(BaseDir, "setting");
    public static string PuzzleDir => Path.Combine(BaseDir, "puzzles");
    public static string SaveDir => Path.Combine(BaseDir, "saves");
    public static string LogDir => Path.Combine(BaseDir, "logs");

    /// <summary>한 퍼즐을 종류마다 따로 진행: {퍼즐 Id}.{모드 Id}.pzsave</summary>
    public static string ProgressPath(Guid puzzleId, string modeId) =>
        Path.Combine(SaveDir, $"{puzzleId:N}.{modeId}{Core.Storage.ProgressFile.Extension}");

    /// <summary>예전(형식 1) 진행 파일: 퍼즐 Id 하나에 하나</summary>
    public static string LegacyProgressPath(Guid puzzleId) => Path.Combine(SaveDir, puzzleId.ToString("N") + Core.Storage.ProgressFile.Extension);

    /// <summary>
    /// 이 퍼즐을 이 종류로 하던 진행 (없으면 null). 모드 Id가 바뀐 종류는 예전 Id 파일도 (ModeIds),
    /// 예전(형식 1) 진행 파일은 같은 종류일 때만
    /// </summary>
    public static Core.Model.ProgressDocument? LoadProgress(Guid puzzleId, string modeId)
    {
        var p = Core.Storage.ProgressFile.TryLoad(ProgressPath(puzzleId, modeId));
        foreach (var old in Core.Modes.ModeIds.OldIdsOf(modeId)) p ??= Core.Storage.ProgressFile.TryLoad(ProgressPath(puzzleId, old));
        p ??= Core.Storage.ProgressFile.TryLoad(LegacyProgressPath(puzzleId));
        if (p == null) return null;
        p.ModeId = Core.Modes.ModeIds.Current(p.ModeId);
        return p.ModeId == modeId ? p : null;
    }
}
