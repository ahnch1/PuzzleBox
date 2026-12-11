using System.Text.Json;
using PuzzleBox.Core.Model;

namespace PuzzleBox.Core.Storage;

/// <summary>진행 파일 (.pzsave, JSON). 이미지가 없어 암호화하지 않음. 자동 저장이 잦으므로 안전하게 덮어씀</summary>
public static class ProgressFile
{
    public const string Extension = ".pzsave";

    public static void Save(string path, ProgressDocument progress)
    {
        progress.Saved = DateTimeOffset.Now;
        SafeFile.WriteAllBytes(path, JsonSerializer.SerializeToUtf8Bytes(progress, PuzzleJson.Options));
    }

    public static ProgressDocument Load(string path) =>
        JsonSerializer.Deserialize<ProgressDocument>(File.ReadAllBytes(path), PuzzleJson.Options)
        ?? throw new PuzzleFileException("진행 파일을 읽을 수 없습니다.");

    public static ProgressDocument? TryLoad(string path)
    {
        try { return File.Exists(path) ? Load(path) : null; }
        catch (Exception e) when (e is JsonException or IOException or PuzzleFileException) { return null; }
    }
}
