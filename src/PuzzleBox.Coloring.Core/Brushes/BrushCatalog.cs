namespace PuzzleBox.Coloring.Brushes;

/// <summary>브러시 종류 (MyNote 브러시에서 가져옴). 진행 파일에는 이름으로 저장하므로 순서를 바꿔도 됨</summary>
public enum BrushKind
{
    Ballpen, GelPen, FountainPen,
    Pencil, ColorPencil, Crayon,
    BrushFine, BrushThick, Watercolor,
    Highlighter, Airbrush,
}

/// <summary>도구 막대 분류</summary>
public enum BrushCategory { Pen, Pencil, Brush, Etc }

/// <summary>그리는 방식</summary>
public enum BrushStyle
{
    /// <summary>연속선 (펜 · 붓): 원 + 접선 사다리꼴을 한 번에 칠함</summary>
    Solid,
    /// <summary>종이 결 질감 (연필 · 색연필 · 크레파스): 종이 무늬에 따라 듬성듬성</summary>
    Grain,
    /// <summary>반투명 물감 + 번짐 + 마르며 진해지는 가장자리 (수채화)</summary>
    Watercolor,
    /// <summary>입자 흩뿌리기 (에어브러시)</summary>
    Spray,
}

/// <summary>브러시별 고정 특성 (굵기는 이미지 픽셀)</summary>
/// <param name="MinSpeedFactor">아주 빠를 때 굵기 비율 (1 = 속도 무시, 마우스에는 필압이 없으므로 속도로 굵기 변화)</param>
/// <param name="TaperWidths">시작 · 끝을 뾰족하게 만드는 길이 (굵기 배수, 0 = 없음)</param>
/// <param name="Opacity">불투명도</param>
/// <param name="Grain">종이 결 세기 0~1 (Grain 방식)</param>
/// <param name="GrainScale">종이 결 크기 (픽셀)</param>
public sealed record BrushInfo(
    BrushKind Kind, string Name, BrushCategory Category, BrushStyle Style, float DefaultWidth,
    float Opacity = 1f, float MinSpeedFactor = 1f, float TaperWidths = 0f, float Grain = 0f, float GrainScale = 1f)
{
    public const float MinWidth = 1f, MaxWidth = 150f;
}

public static class BrushCatalog
{
    public static readonly IReadOnlyList<BrushInfo> All =
    [
        // ---- 펜 ----
        new(BrushKind.Ballpen, "볼펜", BrushCategory.Pen, BrushStyle.Solid, 4f),
        new(BrushKind.GelPen, "젤펜", BrushCategory.Pen, BrushStyle.Solid, 6f, Opacity: 0.95f),
        new(BrushKind.FountainPen, "만년필", BrushCategory.Pen, BrushStyle.Solid, 7f, MinSpeedFactor: 0.55f, TaperWidths: 1f),
        // ---- 연필 ----
        new(BrushKind.Pencil, "연필", BrushCategory.Pencil, BrushStyle.Grain, 5f, Opacity: 0.85f, MinSpeedFactor: 0.9f, Grain: 0.6f, GrainScale: 1.2f),
        new(BrushKind.ColorPencil, "색연필", BrushCategory.Pencil, BrushStyle.Grain, 9f, Opacity: 0.9f, MinSpeedFactor: 0.9f, Grain: 0.5f, GrainScale: 1.5f),
        new(BrushKind.Crayon, "크레파스", BrushCategory.Pencil, BrushStyle.Grain, 20f, Opacity: 0.95f, Grain: 0.72f, GrainScale: 2.4f),
        // ---- 붓 ----
        new(BrushKind.BrushFine, "가는 붓", BrushCategory.Brush, BrushStyle.Solid, 10f, MinSpeedFactor: 0.5f, TaperWidths: 4f),
        new(BrushKind.BrushThick, "굵은 붓", BrushCategory.Brush, BrushStyle.Solid, 26f, MinSpeedFactor: 0.45f, TaperWidths: 3f),
        new(BrushKind.Watercolor, "수채화 붓", BrushCategory.Brush, BrushStyle.Watercolor, 34f, Opacity: 0.55f, MinSpeedFactor: 0.6f, TaperWidths: 1.5f),
        // ---- 기타 ----
        new(BrushKind.Highlighter, "형광펜", BrushCategory.Etc, BrushStyle.Solid, 24f, Opacity: 0.4f),
        new(BrushKind.Airbrush, "에어브러시", BrushCategory.Etc, BrushStyle.Spray, 40f, Opacity: 0.35f),
    ];

    static readonly Dictionary<BrushKind, BrushInfo> ByKind = All.ToDictionary(b => b.Kind);

    public static BrushInfo Get(BrushKind kind) => ByKind.TryGetValue(kind, out var b) ? b : All[0];

    public static string CategoryName(BrushCategory c) => c switch
    {
        BrushCategory.Pen => "펜",
        BrushCategory.Pencil => "연필",
        BrushCategory.Brush => "붓",
        _ => "기타",
    };
}
