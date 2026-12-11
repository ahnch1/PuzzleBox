using System.Text.Json.Nodes;
using PuzzleBox.Core.Grid;
using PuzzleBox.Core.Storage;

namespace PuzzleBox.LinkPix;

/// <summary>
/// 같은 값 연결 설정 (기획서 3.5): 가로 칸(세로는 그림 비율), 색 수, 경로 최대 길이.
/// 에디터가 픽셀화 · 색 줄이기 · 경로 생성 후 Palette(#RRGGBB), Cells(칸마다 색 번호), Paths(정답 경로)를 저장
/// </summary>
public sealed record LinkPixOptions(
    int Columns = 15, int Rows = 0, int Colors = 3, int MaxLength = 8,
    List<string>? Palette = null, string? Cells = null, List<int[]>? Paths = null, bool Unique = false)
{
    public static readonly int[] Sizes = [10, 15, 20, 25];
    public const int MinColors = 2, MaxColors = 6, MinRows = 5, MaxRows = 30;

    public static int RowsFor(int columns, int imageWidth, int imageHeight) =>
        Math.Clamp((int)Math.Round((double)columns * imageHeight / imageWidth), MinRows, MaxRows);

    public GridSize Grid(int imageWidth, int imageHeight) => new(Columns, Rows >= MinRows ? Rows : RowsFor(Columns, imageWidth, imageHeight));

    /// <summary>저장된 퍼즐 (칸 수 · 경로가 맞지 않으면 null)</summary>
    public LinkPixPuzzle? Puzzle(GridSize grid)
    {
        if (Cells == null || Cells.Length != grid.Count || Paths == null || Palette == null) return null;
        var colors = Cells.Select(ch => ch - '0').ToArray();
        if (colors.Any(c => c < 0 || c >= Palette.Count)) return null;
        var p = new LinkPixPuzzle(grid, colors, Paths);
        return p.IsValid ? p : null;
    }

    public JsonObject ToJson() => ModeData.Write(this);
    public static LinkPixOptions FromJson(JsonObject? data)
    {
        var o = ModeData.Read(data, () => new LinkPixOptions());
        return o with { Columns = Math.Clamp(o.Columns, 5, 30), Colors = Math.Clamp(o.Colors, MinColors, MaxColors), MaxLength = Math.Clamp(o.MaxLength, 2, 16) };
    }
}
