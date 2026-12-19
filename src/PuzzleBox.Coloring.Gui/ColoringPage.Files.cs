using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using PuzzleBox.Core.Model;
using PuzzleBox.Gui.Imaging;

namespace PuzzleBox.Coloring.Gui;

/// <summary>컬러링 화면: 도안 열기 (이미지 파일 · zip 도안집), 그림 저장</summary>
public sealed partial class ColoringPage
{
    /// <summary>도안의 긴 쪽 최대 픽셀 (더 크면 줄임)</summary>
    const int MaxSide = 2520;
    const int ThumbSize = 80;

    ColoringBook? _book;
    string? _lastDir;

    void OpenDesign()
    {
        var exts = string.Join(";", ColoringBook.ImageExtensions.Select(e => "*" + e));
        using var dlg = new OpenFileDialog
        {
            Title = "도안 열기",
            Filter = $"도안 (이미지 · zip)|{exts};*.zip|도안 zip (*.zip)|*.zip|이미지|{exts}",
            InitialDirectory = _lastDir ?? "",
        };
        if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
        _lastDir = Path.GetDirectoryName(dlg.FileName);
        if (ColoringBook.IsZip(dlg.FileName)) OpenBook(dlg.FileName);
        else OpenImageFile(dlg.FileName);
    }

    void OpenBook(string path)
    {
        ColoringBook book;
        try { book = ColoringBook.Open(path); }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            Warn($"zip 파일을 열 수 없습니다.\n{e.Message}");
            return;
        }
        if (book.Count == 0) { Warn("zip 안에 도안 이미지(png · jpg · bmp · gif)가 없습니다."); return; }

        var pages = new List<(string, Image)>();
        Cursor = Cursors.WaitCursor;
        try
        {
            for (int i = 0; i < book.Count; i++) pages.Add((book.TitleOf(i), Thumb(book, i)));
            _book = book;
            _tools.SetBook(book.Title, pages);
        }
        finally
        {
            foreach (var (_, img) in pages) img.Dispose();
            Cursor = Cursors.Default;
        }
        OpenBookPage(0);
    }

    static Bitmap Thumb(ColoringBook book, int index)
    {
        var thumb = new Bitmap(ThumbSize, ThumbSize);
        using var g = Graphics.FromImage(thumb);
        g.Clear(Color.White);
        try
        {
            using var img = ImageTools.Load(book.Read(index));
            float s = Math.Min((float)ThumbSize / img.Width, (float)ThumbSize / img.Height);
            float w = img.Width * s, h = img.Height * s;
            g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
            g.DrawImage(img, (ThumbSize - w) / 2, (ThumbSize - h) / 2, w, h);
        }
        catch (Exception e) when (e is ArgumentException or IOException or InvalidDataException or OutOfMemoryException)
        {
            g.DrawString("?", Theme.TitleFont, System.Drawing.Brushes.Gray, 30, 24);   // 읽을 수 없는 이미지
        }
        g.DrawRectangle(Pens.Silver, 0, 0, ThumbSize - 1, ThumbSize - 1);
        return thumb;
    }

    void OpenBookPage(int index)
    {
        if (_book == null || index < 0 || index >= _book.Count) return;
        byte[] bytes;
        try { bytes = _book.Read(index); }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            Warn($"도안을 읽을 수 없습니다.\n{e.Message}");
            return;
        }
        if (MakeDocument(bytes, _book.TitleOf(index), _book.IdOf(index)) is { } doc) RequestPlay(doc);
        else SyncBookSelection();
    }

    void StepBook(int delta)
    {
        if (_book == null) return;
        int now = Puzzle == null ? -1 : Enumerable.Range(0, _book.Count).FirstOrDefault(i => _book.IdOf(i) == Puzzle.Id, -1);
        int next = Math.Clamp(now + delta, 0, _book.Count - 1);
        if (next != now) OpenBookPage(next);
    }

    /// <summary>도안 목록에서 지금 도안을 고른 상태로 (도안집 밖 퍼즐이면 선택 없음)</summary>
    void SyncBookSelection()
    {
        if (_book == null) return;
        int now = Puzzle == null ? -1 : Enumerable.Range(0, _book.Count).FirstOrDefault(i => _book.IdOf(i) == Puzzle.Id, -1);
        _tools.SelectBookPage(now);
    }

    void OpenImageFile(string path)
    {
        byte[] bytes;
        try { bytes = File.ReadAllBytes(path); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Warn(e.Message);
            return;
        }
        _book = null;
        _tools.SetBook(null, []);
        if (MakeDocument(bytes, Path.GetFileNameWithoutExtension(path), ColoringBook.IdOfFile(path)) is { } doc) RequestPlay(doc);
    }

    /// <summary>도안 이미지 → 메모리 퍼즐 (흰 바탕에 얹고, 너무 크면 줄임). Id는 파일마다 고정 → 진행 이어 하기</summary>
    PuzzleDocument? MakeDocument(byte[] bytes, string title, Guid id)
    {
        Bitmap src;
        try { src = ImageTools.Load(bytes); }
        catch (Exception e) when (e is ArgumentException or OutOfMemoryException or ExternalException)
        {
            Warn($"'{title}'은(는) 읽을 수 없는 이미지입니다.");
            return null;
        }
        using (src)
        {
            double s = Math.Min(1.0, (double)MaxSide / Math.Max(src.Width, src.Height));
            int w = Math.Max(1, (int)Math.Round(src.Width * s)), h = Math.Max(1, (int)Math.Round(src.Height * s));
            using var flat = new Bitmap(w, h, PixelFormat.Format24bppRgb);
            using (var g = Graphics.FromImage(flat))
            {
                g.Clear(Color.White);
                g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                g.DrawImage(src, 0, 0, w, h);
            }
            var doc = new PuzzleDocument
            {
                Id = id, ModeId = ColoringMode.ModeId, Title = title, ImageWidth = w, ImageHeight = h,
                Seed = BitConverter.ToUInt64(id.ToByteArray(), 0),
            };
            doc.Assets[AssetNames.Original] = ImageTools.ToPng(flat);
            return doc;
        }
    }

    /// <summary>칠한 것을 모두 지우고 새로 (설정 줄의 선 인식 · 번짐 반영)</summary>
    void Repaint()
    {
        if (_game is { CanUndo: true } && MessageBox.Show(FindForm(), "지금까지 칠한 것을 모두 지우고 새로 칠할까요?", Text,
                MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        NewShuffle();
    }

    void SavePicture()
    {
        if (_canvas == null || Puzzle == null) return;
        using var dlg = new SaveFileDialog
        {
            Title = "그림 저장", Filter = "PNG 이미지 (*.png)|*.png|JPEG 이미지 (*.jpg)|*.jpg",
            FileName = (string.IsNullOrWhiteSpace(Puzzle.Title) ? "컬러링" : Puzzle.Title) + "_색칠", InitialDirectory = _lastDir ?? "",
        };
        if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
        try { _canvas.Composite.Save(dlg.FileName, dlg.FilterIndex == 2 ? ImageFormat.Jpeg : ImageFormat.Png); }
        catch (Exception e) when (e is ExternalException or IOException or UnauthorizedAccessException) { Warn(e.Message); }
    }

    void Warn(string text) => MessageBox.Show(FindForm(), text, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
}
