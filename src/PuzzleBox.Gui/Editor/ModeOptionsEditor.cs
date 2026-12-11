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
}
