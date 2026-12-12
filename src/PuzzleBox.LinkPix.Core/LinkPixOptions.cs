using System.Text.Json.Nodes;
using PuzzleBox.Core.Grid;
using PuzzleBox.Core.Storage;

namespace PuzzleBox.LinkPix;

/// <summary>
/// 같은 값 연결 설정 (기획서 3.5): 가로 칸(세로는 그림 비율), 색 수, 경로 최대 길이.
/// 퍼즐 파일에는 이 설정만 저장. 픽셀화 · 색 줄이기 · 경로 생성은 플레이할 때 그림 + 설정 + 판 시드로 만듦
/// (예전 파일의 Rows · Palette · Cells · Paths · Unique는 읽을 때 무시)
/// </summary>
public sealed record LinkPixOptions(int Columns = 15, int Colors = 3, int MaxLength = 8)
{
    public static readonly int[] Sizes = [10, 15, 20, 25];
    public const int MinColors = 2, MaxColors = 6, MinRows = 5, MaxRows = 30, MinLength = 3, MaxLengthLimit = 12;

    public static int RowsFor(int columns, int imageWidth, int imageHeight) =>
        Math.Clamp((int)Math.Round((double)columns * imageHeight / imageWidth), MinRows, MaxRows);

    /// <summary>그림 크기에 맞춘 격자 (세로 칸 수는 그림 비율)</summary>
    public GridSize Grid(int imageWidth, int imageHeight) => new(Columns, RowsFor(Columns, imageWidth, imageHeight));

    /// <summary>가장 가까운 크기 (Sizes 중 하나)</summary>
    public static int NearestSize(int columns) => Sizes.OrderBy(s => Math.Abs(s - columns)).First();

    public JsonObject ToJson() => ModeData.Write(this);

    /// <summary>읽고 정규 형태로 (크기는 Sizes 중 하나, 색 수 · 길이는 범위 안)</summary>
    public static LinkPixOptions FromJson(JsonObject? data)
    {
        var o = ModeData.Read(data, () => new LinkPixOptions());
        return new LinkPixOptions(NearestSize(o.Columns), Math.Clamp(o.Colors, MinColors, MaxColors), Math.Clamp(o.MaxLength, MinLength, MaxLengthLimit));
    }
}
