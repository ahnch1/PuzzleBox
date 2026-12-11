namespace PuzzleBox.Minesweeper;

/// <summary>지뢰찾기 설정 (기획서 3.8: 10×10 ~ 30×30, 목숨 3개)</summary>
public sealed record MinesweeperOptions(int Columns = 10, int Rows = 10, int Mines = 15, int Lives = 3, bool NoGuess = true)
{
    public const int MinSize = 10, MaxSize = 30;
}
