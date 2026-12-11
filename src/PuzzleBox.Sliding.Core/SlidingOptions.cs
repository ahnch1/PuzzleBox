using System.Text.Json.Nodes;
using PuzzleBox.Core.Grid;
using PuzzleBox.Core.Storage;

namespace PuzzleBox.Sliding;

/// <summary>슬라이딩 퍼즐 설정 (기획서 3.2: 4×4, 5×5 ~ 9×9, 빈칸 1개)</summary>
public sealed record SlidingOptions(int Size = 4)
{
    public const int MinSize = 4, MaxSize = 9;

    public GridSize Grid { get { int n = Math.Clamp(Size, MinSize, MaxSize); return new(n, n); } }

    public JsonObject ToJson() => ModeData.Write(this);
    public static SlidingOptions FromJson(JsonObject? data) => ModeData.Read(data, () => new SlidingOptions());
}
