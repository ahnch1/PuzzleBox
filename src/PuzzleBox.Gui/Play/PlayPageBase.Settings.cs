using System.Text.Json.Nodes;
using PuzzleBox.Core.Model;

namespace PuzzleBox.Gui.Play;

/// <summary>
/// 플레이 화면 설정: 퍼즐 파일 Modes[ModeId] ↔ 화면 맨 위 설정 줄(PlaySettingsBar).
/// 판은 Settings · Seed로 만들고, '새 퍼즐'에서 바꾼 설정을 파일에도 저장할지 물어봄.
/// </summary>
public abstract partial class PlayPageBase
{
    /// <summary>설정 JSON을 이 종류의 정규 형태로 (예: XOptions.FromJson(raw).ToJson()). 비교 · 저장에 씀</summary>
    protected virtual JsonObject NormalizeSettings(JsonObject raw) => raw;
    /// <summary>설정 줄에 값 보이기 (판을 열거나 새로 만들 때)</summary>
    protected virtual void ShowSettings(JsonObject settings) { }
    /// <summary>설정 줄에서 고른 값을 current(지금 판 설정의 복사본)에 덮어 돌려줌. 설정 줄이 없으면 null</summary>
    protected virtual JsonObject? ReadSettings(JsonObject current) => null;
    /// <summary>지금 판의 설정 (정규 형태). StartNew · Restore에서 읽음</summary>
    protected JsonObject Settings => _settings;
    /// <summary>지금 판의 시드. 이미지에서 만드는 데이터(경로, 배치 …)도 이 시드로</summary>
    protected ulong Seed => _seed;

    /// <summary>
    /// 설정 줄 값을 새 판에 반영. 퍼즐 파일의 설정과 다르면 파일에도 저장할지 물음
    /// (예: 저장 · 아니요: 이번 판만 · 취소: 새 판을 만들지 않고 설정 줄을 되돌림)
    /// </summary>
    bool TakeSettings()
    {
        var read = ReadSettings(_settings.DeepClone().AsObject());
        if (read == null) return true;
        read = NormalizeSettings(read);
        if (!JsonNode.DeepEquals(read, NormalizeSettings(Options(Puzzle!))))
        {
            var answer = MessageBox.Show(this,
                "바꾼 설정을 퍼즐 파일에도 저장할까요?\n\n예: 퍼즐 파일에 저장 (다음에 열 때도 이 설정)\n아니요: 저장하지 않고 이번 판에만 사용",
                Text, MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
            if (answer == DialogResult.Cancel) { ShowSettings(_settings); return false; }
            if (answer == DialogResult.Yes)
            {
                Puzzle!.Modes[ModeId] = read.DeepClone().AsObject();
                Puzzle.Modified = DateTimeOffset.Now;
                SaveRequested?.Invoke(Puzzle);
            }
        }
        _settings = read;
        return true;
    }

    public event Action<PuzzleDocument>? SaveRequested;
    public event Action<PuzzleDocument>? PlayRequested;

    /// <summary>화면이 만든 퍼즐 열기: 셸이 저장된 진행을 찾아 OpenPuzzle (셸이 없으면 바로 새 판)</summary>
    protected void RequestPlay(PuzzleDocument puzzle)
    {
        if (PlayRequested != null) PlayRequested(puzzle);
        else OpenPuzzle(puzzle, null);
    }

    /// <summary>새로 섞어 새 판 (설정 줄의 '새 퍼즐' 버튼)</summary>
    protected void NewShuffle()
    {
        Restart(newShuffle: true);
        _view.Focus();
    }
}
