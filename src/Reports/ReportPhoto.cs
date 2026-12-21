using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace NexoClips;

internal static class ReportPhoto
{
    internal static BitmapSource Preview(byte[] bytes)
    {
        using var stream = new MemoryStream(bytes);
        return BitmapFrame.Create(stream, BitmapCreateOptions.IgnoreImageCache, BitmapCacheOption.OnLoad);
    }

    internal static byte[] Encode(string path)
    {
        using var file = File.OpenRead(path);
        if (file.Length > 15 * 1024 * 1024) throw new InvalidDataException();
        var decoder = BitmapDecoder.Create(file, BitmapCreateOptions.DelayCreation, BitmapCacheOption.OnDemand);
        if (decoder is not (PngBitmapDecoder or JpegBitmapDecoder)) throw new InvalidDataException();
        var frame = decoder.Frames[0];
        if ((long)frame.PixelWidth * frame.PixelHeight > 40000000) throw new InvalidDataException();
        // Copy pixels only. Never include the original name, EXIF or GPS metadata.
        for (int limit = 1920; limit >= 960; limit /= 2)
        {
            double scale = Math.Min(1d, (double)limit / Math.Max(frame.PixelWidth, frame.PixelHeight));
            var resized = new TransformedBitmap(frame, new ScaleTransform(scale, scale));
            var pixels = new FormatConvertedBitmap(resized, PixelFormats.Bgr24, null, 0);
            var encoder = new JpegBitmapEncoder { QualityLevel = 85 };
            encoder.Frames.Add(BitmapFrame.Create(pixels, null, null, null));
            using var output = new MemoryStream();
            encoder.Save(output);
            if (output.Length <= 1572864) return output.ToArray();
        }
        throw new InvalidDataException();
    }
}
