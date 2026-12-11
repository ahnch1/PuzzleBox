namespace PuzzleBox.HiddenObject;

/// <summary>
/// 찾을 항목 하나 (기획서 3.6, 6.1 숨은그림 제작):
///   합성 아이템: 투명 배경 PNG(Asset)를 배경 위 (X, Y) 중심에 Scale · Rotation · FlipX로 배치, Z 순서로 겹침.
///     숨기기 보정: Opacity, Feather(가장자리 흐림 px), ColorMatch(배경 색감 맞춤 0~1).
///     판정: Mask (아이템 알파를 줄인 비트맵, MaskSize×MaskSize, base64 비트)
///   외곽선 등록: 이미 그림 속에 있는 물체 — Outline 다각형(이미지 좌표)이 판정 영역, Asset 없음
/// 좌표는 퍼즐 이미지(고정 크기) 픽셀 기준.
/// </summary>
public sealed record HiddenItem
{
    public required string Id { get; init; }
    public string Name { get; init; } = "";
    /// <summary>아이템 이미지 자산 이름 (외곽선 등록이면 null)</summary>
    public string? Asset { get; init; }
    public double X { get; init; }
    public double Y { get; init; }
    /// <summary>아이템 원본 크기 (px). 배치 크기 = 원본 × Scale</summary>
    public int Width { get; init; }
    public int Height { get; init; }
    public double Scale { get; init; } = 1;
    /// <summary>시계 방향 각도 (도)</summary>
    public double Rotation { get; init; }
    public bool FlipX { get; init; }
    public int Z { get; init; }
    public double Opacity { get; init; } = 1;
    public double Feather { get; init; }
    public double ColorMatch { get; init; }
    public int MaskSize { get; init; }
    public string? Mask { get; init; }
    public List<double[]>? Outline { get; init; }

    public bool IsOutline => Outline is { Count: >= 3 };

    /// <summary>자산 이름 규칙</summary>
    public static string AssetName(string id) => $"{HiddenObjectMode.ModeId}/items/{id}.png";
}
