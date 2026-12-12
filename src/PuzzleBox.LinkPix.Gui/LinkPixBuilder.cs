using PuzzleBox.Gui.Imaging;

namespace PuzzleBox.LinkPix.Gui;

/// <summary>
/// 그림 + 설정 + 시드 → 퍼즐 (플레이 화면 · 에디터 미리보기 공용).
/// 픽셀화 → 색 줄이기 → 시드로 경로 생성 → 해가 하나가 되도록 고침. 같은 그림 · 설정 · 시드면 늘 같은 퍼즐
/// (퍼즐 파일에는 설정만 저장하고, 진행 파일의 시드로 같은 판을 다시 만듦)
/// </summary>
public static class LinkPixBuilder
{
    public sealed record Result(LinkPixPuzzle Puzzle, Color[] Palette, bool Unique);

    /// <param name="image">답안 그림 (없으면 원본)</param>
    public static Result Build(Bitmap image, LinkPixOptions o, ulong seed)
    {
        var grid = o.Grid(image.Width, image.Height);
        var (palette, index) = ColorQuantizer.Reduce(Pixelate.Average(image, grid), o.Colors);
        var (puzzle, unique) = LinkPixSolver.MakeUnique(LinkPixPuzzle.Generate(grid, index, o.MaxLength, seed));
        return new Result(puzzle, palette, unique);
    }
}
