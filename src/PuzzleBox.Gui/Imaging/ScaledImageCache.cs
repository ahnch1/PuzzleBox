using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace PuzzleBox.Gui.Imaging;

/// <summary>
/// 큰 그림을 화면 변환대로 그려 둔 화면 크기 그림. 변환 · 화면 크기 · 원본이 같으면 다시 그리지 않음
/// (확대 · 이동이 없는 동안 경로를 그리거나 표시가 바뀔 때 빠르게)
/// </summary>
public sealed class ScaledImageCache : IDisposable
{
    Bitmap? _bitmap, _source;
    float[]? _key;

    /// <summary>transform: 이미지 좌표 → 화면</summary>
    public Bitmap Get(Bitmap source, Matrix transform, Size screen)
    {
        var key = transform.Elements.Append(screen.Width).Append(screen.Height).ToArray();
        if (_bitmap != null && _source == source && _key != null && key.SequenceEqual(_key)) return _bitmap;
        _bitmap?.Dispose();
        _bitmap = new Bitmap(Math.Max(1, screen.Width), Math.Max(1, screen.Height), PixelFormat.Format32bppPArgb);
        using (var g = Graphics.FromImage(_bitmap))
        {
            float scale = transform.Elements[0];
            g.InterpolationMode = scale < 1 ? InterpolationMode.HighQualityBilinear : InterpolationMode.NearestNeighbor;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.Transform = transform;
            g.DrawImage(source, 0, 0, source.Width, source.Height);
        }
        _source = source;
        _key = key;
        return _bitmap;
    }

    /// <summary>화면 좌표 그대로 그림 (지금 설정된 자르기 영역은 그대로 적용)</summary>
    public static void DrawScreen(Graphics g, Bitmap screenImage)
    {
        var state = g.Save();
        g.ResetTransform();
        g.CompositingQuality = CompositingQuality.HighSpeed;
        g.InterpolationMode = InterpolationMode.NearestNeighbor;
        g.DrawImageUnscaled(screenImage, 0, 0);
        g.Restore(state);
    }

    /// <summary>원본 그림 내용이 바뀜: 다음 Get에서 다시 그림</summary>
    public void Reset() => _source = null;

    public void Dispose() { _bitmap?.Dispose(); _bitmap = null; }
}
