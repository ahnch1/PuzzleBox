using System.Text.Json;
using System.Text.Json.Serialization;

namespace PuzzleBox.Core.Storage;

/// <summary>퍼즐 · 진행 파일 공용 JSON 설정</summary>
public static class PuzzleJson
{
    public static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };
}
