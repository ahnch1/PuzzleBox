using System.Text.Json.Nodes;
using PuzzleBox.Core.Grid;
using PuzzleBox.Core.Storage;

namespace PuzzleBox.Rotation;

/// <summary>회전 퍼즐 설정 (기획서 3.1). 퍼즐 파일 ModeData에 저장</summary>
public sealed record RotationOptions(int Columns = 4, int Rows = 4)
{
    public const int MinSize = 3, MaxSize = 9;

    public GridSize Grid => new(Math.Clamp(Columns, MinSize, MaxSize), Math.Clamp(Rows, MinSize, MaxSize));

    public JsonObject ToJson() => ModeData.Write(this);
    public static RotationOptions FromJson(JsonObject? data) => ModeData.Read(data, () => new RotationOptions());
}
