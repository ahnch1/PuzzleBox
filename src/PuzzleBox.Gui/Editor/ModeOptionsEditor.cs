using System.Text.Json.Nodes;
using PuzzleBox.Core.Grid;
using PuzzleBox.Core.Model;

namespace PuzzleBox.Gui.Editor;

/// <summary>에디터 안의 종류별 설정 화면 (퍼즐 파일 ModeData를 읽고 씀)</summary>
public abstract class ModeOptionsEditor : UserControl
{
    public event Action? Changed;
    protected void OnChanged() => Changed?.Invoke();

    public abstract void LoadOptions(JsonObject data);
    public abstract JsonObject SaveOptions();
    /// <summary>미리보기에 그릴 격자 (없으면 null)</summary>
    public abstract GridSize? PreviewGrid { get; }
    /// <summary>이미지 크기가 바뀌었을 때 (타일 크기 안내 등)</summary>
    public virtual void SetImageSize(ImagePreset preset) { }

    /// <summary>지금 자르기로 만든 퍼즐 이미지 (고정 크기, 받은 쪽이 Dispose). 원본이 없으면 null</summary>
    public Func<Bitmap?>? ImageProvider { get; set; }
    /// <summary>지금 자르기 · 위치 보정으로 만든 답안 이미지 (고정 크기, 받은 쪽이 Dispose). 답안이 없으면 null</summary>
    public Func<Bitmap?>? AnswerProvider { get; set; }

    /// <summary>종류별 자산 (아이템 이미지 등). 이름은 "모드Id/…" 형태 — 저장할 때 퍼즐 파일에 들어감</summary>
    public virtual IReadOnlyDictionary<string, byte[]> SaveAssets() => new Dictionary<string, byte[]>();
    public virtual void LoadAssets(IReadOnlyDictionary<string, byte[]> assets) { }
}
