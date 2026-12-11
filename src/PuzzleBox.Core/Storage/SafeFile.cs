namespace PuzzleBox.Core.Storage;

/// <summary>임시 파일에 쓴 뒤 바꿔치기: 저장 중 앱이 꺼져도(태블릿 백그라운드 종료 등) 기존 파일이 깨지지 않음</summary>
internal static class SafeFile
{
    public static void WriteAllBytes(string path, byte[] bytes)
    {
        var full = Path.GetFullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        var tmp = full + ".tmp";
        File.WriteAllBytes(tmp, bytes);
        File.Move(tmp, full, overwrite: true);
    }
}
