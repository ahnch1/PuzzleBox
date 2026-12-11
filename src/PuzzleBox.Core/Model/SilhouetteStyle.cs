namespace PuzzleBox.Core.Model;

/// <summary>원본 이미지를 실루엣으로 만드는 방식 (기획서 4.2)</summary>
public enum SilhouetteKind
{
    /// <summary>실루엣 없이 원본 그대로 (답안 이미지가 없는 일반 퍼즐)</summary>
    None,
    Solid,
    Outline,
    Shade,
    /// <summary>기본값: 윤곽선 + 옅은 명암</summary>
    OutlineShade,
}

public sealed record SilhouetteStyle(SilhouetteKind Kind = SilhouetteKind.OutlineShade, float Threshold = 0.5f, float ShadeAmount = 0.3f);
