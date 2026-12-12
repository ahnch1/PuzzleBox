using System.Text.Json.Serialization;
using System.Text.Json.Nodes;
using PuzzleBox.Core.Grid;
using PuzzleBox.Core.Storage;

namespace PuzzleBox.Rotation;

/// <summary>
/// 회전 퍼즐 판 설정 (기획서 3.1): 크기 · 회전 포함. 에디터와 플레이 화면(맨 위 설정 줄)에서 고름.
/// 퍼즐 파일 Modes[모드 Id]에 저장 (플레이 화면에서 바꾼 값은 저장할지 물어봄)
/// </summary>
public sealed record RotationOptions(int Columns = 4, int Rows = 4, bool Rotate = true)
{
    public const int MinSize = 3, MaxSize = 9;

    [JsonIgnore]   // 계산 값: 파일에 저장하지 않음
    public GridSize Grid => new(Math.Clamp(Columns, MinSize, MaxSize), Math.Clamp(Rows, MinSize, MaxSize));

    public JsonObject ToJson() => ModeData.Write(this);
    public static RotationOptions FromJson(JsonObject? data) => ModeData.Read(data, () => new RotationOptions());
}
