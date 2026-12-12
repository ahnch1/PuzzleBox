using PuzzleBox.Gui.Imaging;

namespace PuzzleBox.LinkPix.Gui;

/// <summary>
/// 그림 + 설정 + 시드 → 퍼즐 (플레이 화면 · 에디터 미리보기 공용).
/// 칸 색 만들기(평균: 픽셀화 → 색 줄이기 / 양자화: BlockQuantizer) → 기준 밝기로 블럭 칸 고르기(나머지는 빈 배경)
/// → 시드로 경로 생성 → 해가 하나가 되도록 고침. 같은 그림 · 설정 · 시드면 늘 같은 퍼즐
/// (퍼즐 파일에는 설정만 저장하고, 진행 파일의 시드로 같은 판을 다시 만듦)
/// </summary>
public static class LinkPixBuilder
{
    /// <param name="Palette">칸 색 (밝은 색부터)</param>
    /// <param name="BlockColors">팔레트 색마다 블럭인지 (아니면 그 색의 칸은 빈 배경)</param>
    public sealed record Result(LinkPixPuzzle Puzzle, Color[] Palette, bool[] BlockColors, bool Unique)
    {
        /// <summary>블럭 칸 비율 0~1</summary>
        public double Density => Puzzle.Grid.Count == 0 ? 0 : Puzzle.BlockCount / (double)Puzzle.Grid.Count;
    }

    /// <param name="image">답안 그림 (없으면 원본)</param>
    public static Result Build(Bitmap image, LinkPixOptions o, ulong seed)
    {
        var grid = o.Grid(image.Width, image.Height);
        var (palette, index) = Colorize(image, grid, o);
        var rgb = palette.Select(c => (c.R << 16) | (c.G << 8) | c.B).ToArray();
        var colors = o.ApplyBlocks(index, rgb);   // 기준 100%면 index 그대로 (예전과 같은 퍼즐)
        var (puzzle, unique) = LinkPixSolver.MakeUnique(LinkPixPuzzle.Generate(grid, colors, o.MaxLength, seed));
        return new Result(puzzle, palette, o.BlockColors(rgb), unique);
    }

    /// <summary>칸 색 (팔레트 + 칸마다 팔레트 번호)</summary>
    static (Color[] Palette, int[] Index) Colorize(Bitmap image, PuzzleBox.Core.Grid.GridSize grid, LinkPixOptions o)
    {
        if (o.Method == LinkPixMethod.Quantize)
        {
            var q = BlockImaging.Quantize(image, grid, o.Colors);
            return (q.Palette.Select(BlockImaging.ColorOf).ToArray(), q.Cells);
        }
        return ColorQuantizer.Reduce(Pixelate.Average(image, grid), o.Colors);
    }
}
