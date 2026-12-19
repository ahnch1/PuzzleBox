using System.Text.Json.Nodes;
using PuzzleBox.Core.Storage;

namespace PuzzleBox.Coloring;

/// <summary>
/// 컬러링 설정: 선 인식 기준(밝기 0~255, 이보다 어두우면 선), 번짐(채울 때 선 쪽으로 더 칠할 픽셀 수 —
/// 선 가장자리의 흐린 픽셀에 흰 테두리가 남지 않게). 칠할 영역은 이미지와 이 값으로 플레이할 때 만든다
/// </summary>
public sealed record ColoringOptions(int LineThreshold = 160, int Bleed = 1)
{
    public const int MinThreshold = 40, MaxThreshold = 240, MaxBleed = 4;

    public JsonObject ToJson() => ModeData.Write(this);

    public static ColoringOptions FromJson(JsonObject? data)
    {
        var o = ModeData.Read(data, () => new ColoringOptions());
        return o with
        {
            LineThreshold = Math.Clamp(o.LineThreshold, MinThreshold, MaxThreshold),
            Bleed = Math.Clamp(o.Bleed, 0, MaxBleed),
        };
    }
}
