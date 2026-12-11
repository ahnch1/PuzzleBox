using System.Text.Json;
using System.Text.Json.Nodes;

namespace PuzzleBox.Core.Storage;

/// <summary>종류별 설정 · 상태 ↔ JSON (PuzzleDocument.ModeData, ProgressDocument.State)</summary>
public static class ModeData
{
    public static JsonObject Write<T>(T value) =>
        JsonSerializer.SerializeToNode(value, PuzzleJson.Options)?.AsObject() ?? new JsonObject();

    /// <summary>읽기 실패(빈 값, 형식 다름)면 fallback</summary>
    public static T Read<T>(JsonObject? data, Func<T> fallback)
    {
        if (data == null || data.Count == 0) return fallback();
        try { return data.Deserialize<T>(PuzzleJson.Options) ?? fallback(); }
        catch (JsonException) { return fallback(); }
    }
}
