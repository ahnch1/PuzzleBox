using PuzzleBox.Core.Imaging;
using PuzzleBox.Gui.Imaging;
using PuzzleBox.Gui.Play;

namespace PuzzleBox.Gui.Board;

/// <summary>
/// 격자 타일 판 퍼즐 화면 공용 (회전 · 슬라이딩 …): TileBoardView + 보기(제자리 표시 · 반투명 가이드 · 원본 보기).
/// 공통 진행(시간 · 실행 취소 · 완성 · 저장)은 PlayPageBase.
/// </summary>
public abstract class BoardPageBase : PlayPageBase
{
    protected readonly TileBoardView Board;
    Bitmap? _quantized;
    (int Size, int Colors) _quantKey;

    protected BoardPageBase(string emptyText) : this(emptyText, new TileBoardView()) { }

    BoardPageBase(string emptyText, TileBoardView board) : base(emptyText, board) => Board = board;

    protected override IEnumerable<ToolStripItem> ViewMenuItems()
    {
        ToolStripMenuItem Toggle(string text, Keys key, Action<bool> set)
        {
            var mi = new ToolStripMenuItem(text, null, null, key);
            mi.Click += (_, _) => { mi.Checked = !mi.Checked; set(mi.Checked); };
            return mi;
        }
        yield return Toggle("제자리 표시(&C)", Keys.F2, v => Board.ShowCorrect = v);
        yield return Toggle("반투명 가이드(&G)", Keys.F3, v => Board.ShowGuide = v);
        yield return Toggle("원본 보기(&V)", Keys.F4, v => Board.ShowOriginal = v);
    }

    protected override void OnImagesReady(Bitmap display, Bitmap? answer)
    {
        _quantized?.Dispose();
        _quantized = null;
        Board.SetImages(display, answer);
    }

    /// <summary>
    /// 판에 쓸 그림 정하기 (판을 만들 때마다): 원본(실루엣) 그대로 또는 양자화한 블럭 그림.
    /// 양자화 결과는 (블럭 수, 색 수)마다 한 번만 만듦. 판에 넣은 그림을 돌려줌
    /// </summary>
    protected Bitmap? UseBoardImage(ImageStyle style, int quantSize, int quantColors)
    {
        var src = DisplayImage;
        if (src == null) return null;
        var image = src;
        if (style == ImageStyle.Quantized)
        {
            if (_quantized == null || _quantKey != (quantSize, quantColors))
            {
                Cursor = Cursors.WaitCursor;
                try
                {
                    var blocks = BlockImaging.Quantize(src, BlockImaging.GridFor(quantSize, src.Width, src.Height), quantColors);
                    _quantized?.Dispose();
                    _quantized = BlockImaging.Render(blocks, src.Width, src.Height);
                    _quantKey = (quantSize, quantColors);
                }
                finally { Cursor = Cursors.Default; }
            }
            image = _quantized;
        }
        Board.SetImages(image, AnswerImage);
        return image;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _quantized?.Dispose();
        base.Dispose(disposing);
    }
    protected override void OnCompletedChanged(bool completed) => Board.Completed = completed;
}
