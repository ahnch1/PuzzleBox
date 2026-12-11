using System.Text.Json.Nodes;
using PuzzleBox.Core.Grid;
using PuzzleBox.Core.Storage;

namespace PuzzleBox.Picross;

/// <summary>
/// 피크로스 설정 (기획서 3.4): 가로 칸 10 / 15 / 20 / 25 (세로는 그림 비율), 픽셀화 기준(밝기), 반전,
/// Cells = 정답 칸 마스크 (에디터가 픽셀화 + 수동 수정 후 저장)
/// </summary>
public sealed record PicrossOptions(int Size = 10, int Rows = 0, float Threshold = 0.5f, bool Invert = false, string? Cells = null)
{
    public static readonly int[] Sizes = [10, 15, 20, 25];
    public const int MinRows = 5, MaxRows = 30;

    public static int RowsFor(int size, int imageWidth, int imageHeight) =>
        Math.Clamp((int)Math.Round((double)size * imageHeight / imageWidth), MinRows, MaxRows);

    public GridSize Grid(int imageWidth, int imageHeight) => new(Size, Rows >= MinRows ? Rows : RowsFor(Size, imageWidth, imageHeight));

    public bool[]? Solution(GridSize grid) => CellMask.Decode(Cells, grid.Count);

    public JsonObject ToJson() => ModeData.Write(this);
    public static PicrossOptions FromJson(JsonObject? data)
    {
        var o = ModeData.Read(data, () => new PicrossOptions());
        return o with { Size = Math.Clamp(o.Size, 5, 30), Threshold = Math.Clamp(o.Threshold, 0.05f, 0.95f) };
    }
}
