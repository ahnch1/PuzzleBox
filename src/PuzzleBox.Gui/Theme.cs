namespace PuzzleBox.Gui;

/// <summary>공용 색 · 글꼴</summary>
public static class Theme
{
    public static readonly Color Ink = Color.FromArgb(28, 27, 46);          // 탐색 막대 배경
    public static readonly Color InkHover = Color.FromArgb(44, 43, 68);
    public static readonly Color InkActive = Color.FromArgb(58, 57, 88);
    public static readonly Color Muted = Color.FromArgb(150, 150, 175);
    public static readonly Color Surface = Color.FromArgb(243, 243, 248);

    public static readonly Font UiFont = new("맑은 고딕", 9f);
    public static readonly Font UiBold = new("맑은 고딕", 9f, FontStyle.Bold);
    public static readonly Font TitleFont = new("맑은 고딕", 14f, FontStyle.Bold);
    public static readonly Font NavTitle = new("맑은 고딕", 10.5f, FontStyle.Bold);
    public static readonly Font NavSub = new("맑은 고딕", 8.25f);
    public static readonly Font Glyph = new("Segoe UI Symbol", 15f);
}
