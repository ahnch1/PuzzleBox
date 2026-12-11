using System.Text.Json.Nodes;
using PuzzleBox.Core.Storage;

namespace PuzzleBox.Core.Play;

/// <summary>
/// 찾기 퍼즐 공용 진행 (숨은그림 · 틀린그림): 찾은 항목, 오답 · 힌트 횟수, 이동 횟수, 실행 취소(마지막 찾기)
/// </summary>
public sealed class FindProgress
{
    readonly HashSet<string> _found = new();
    readonly Stack<string> _undo = new();

    public int Wrong { get; private set; }
    public int Hints { get; private set; }
    public int Moves { get; private set; }
    public bool CanUndo => _undo.Count > 0;

    public bool IsFound(string id) => _found.Contains(id);
    public int CountFound(IEnumerable<string> ids) => ids.Count(_found.Contains);

    public void MarkFound(string id) { _found.Add(id); _undo.Push(id); Moves++; }
    public void MarkWrong() { Wrong++; Moves++; }
    public void MarkTap() => Moves++;
    public void MarkHint() => Hints++;

    public bool Undo()
    {
        if (!_undo.TryPop(out var id)) return false;
        _found.Remove(id);
        Moves++;
        return true;
    }

    sealed record State(List<string> Found, int Wrong, int Hints, int Moves);

    public JsonObject ToJson() => ModeData.Write(new State(_found.ToList(), Wrong, Hints, Moves));

    /// <summary>validIds에 있는 것만 복원 (퍼즐이 수정돼 없어진 항목은 버림)</summary>
    public static FindProgress FromJson(JsonObject? data, IEnumerable<string> validIds)
    {
        var p = new FindProgress();
        var s = ModeData.Read<State?>(data, () => null);
        if (s == null) return p;
        var ids = validIds.ToHashSet();
        foreach (var id in s.Found.Where(ids.Contains)) p._found.Add(id);
        p.Wrong = s.Wrong; p.Hints = s.Hints; p.Moves = s.Moves;
        return p;
    }
}
