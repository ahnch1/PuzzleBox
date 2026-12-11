namespace PuzzleBox.Maze;

/// <summary>미로찾기 설정 (기획서 3.10: 20×20 ~ 60×60)</summary>
public sealed record MazeOptions(int Columns = 20, int Rows = 20, bool SilhouetteShape = false)
{
    public const int MinSize = 20, MaxSize = 60;
}
