namespace PuzzleBox.SpotDiff;

/// <summary>틀린그림 찾기 설정 (기획서 3.7)</summary>
public sealed record SpotDiffOptions(int DiffThreshold = 32, int MinRegionPixels = 64);
