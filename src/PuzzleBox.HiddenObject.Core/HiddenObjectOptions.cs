namespace PuzzleBox.HiddenObject;

/// <summary>숨은그림 찾기 설정 (기획서 3.6)</summary>
public sealed record HiddenObjectOptions(float HitPadding = 0.15f, int WrongPenaltySeconds = 10);
