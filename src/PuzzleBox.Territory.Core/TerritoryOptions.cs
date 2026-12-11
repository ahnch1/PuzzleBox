namespace PuzzleBox.Territory;

/// <summary>땅따먹기 설정 (기획서 3.9: 기본 턴제, 목표 면적 80%)</summary>
public sealed record TerritoryOptions(float TargetArea = 0.8f, int MaxLines = 20, bool RealTime = false);
