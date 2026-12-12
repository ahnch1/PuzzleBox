using System.Text.Json.Serialization;
using System.Text.Json.Nodes;
using PuzzleBox.Core.Grid;
using PuzzleBox.Core.Imaging;
using PuzzleBox.Core.Storage;

namespace PuzzleBox.Sliding;

/// <summary>
/// 슬라이딩 퍼즐 판 설정 (기획서 3.2: 4×4, 5×5 ~ 9×9, 빈칸 1개) · 그림 방식(원본 / 양자화: 블럭 수 · 색 수). 에디터와 플레이 화면(맨 위 설정 줄)에서 고름.
/// 퍼즐 파일 Modes[모드 Id]에 저장 (플레이 화면에서 바꾼 값은 저장할지 물어봄)
/// </summary>
public sealed record SlidingOptions(int Size = 4, ImageStyle Style = ImageStyle.Original, int QuantSize = 32, int QuantColors = 8)
{
    public const int MinSize = 4, MaxSize = 9;

    [JsonIgnore]   // 계산 값: 파일에 저장하지 않음
    public GridSize Grid { get { int n = Math.Clamp(Size, MinSize, MaxSize); return new(n, n); } }

    public JsonObject ToJson() => ModeData.Write(this);
    public static SlidingOptions FromJson(JsonObject? data)
    {
        var o = ModeData.Read(data, () => new SlidingOptions());
        return o with { Style = BlockQuantizer.Valid(o.Style), QuantSize = BlockQuantizer.SnapSize(o.QuantSize), QuantColors = BlockQuantizer.ClampColors(o.QuantColors) };
    }
}
