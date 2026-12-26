using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using Windows.Storage.Streams;

namespace Dashboard.App;

/// <summary>Turns the picture a player gives to Windows into a small one for the panel: the tablet has 1 GB of memory.</summary>
internal sealed class CoverReader
{
    /// <summary>Twice the size on the panel, whose screen has two dots per pixel.</summary>
    private const int Side = 168;
    private const long JpegQuality = 85;
    private const int MaxSourceBytes = 10_000_000;

    private byte[] _source = [];
    private string? _cover;

    /// <summary>How the last read went, for the log.</summary>
    public string Outcome { get; private set; } = "";

    /// <summary>Returns a data URL, or null when the player gave no usable picture.</summary>
    public async Task<string?> ReadAsync(IRandomAccessStreamReference? thumbnail)
    {
        if (thumbnail is null)
        {
            Outcome = "the player gives no picture";
            return null;
        }
        try
        {
            // Read every time: a player may name the new track first and change the picture a moment later.
            var source = await DownloadAsync(thumbnail);
            if (source.AsSpan().SequenceEqual(_source)) return _cover;
            Outcome = $"{source.Length} bytes, not drawn";
            // Remembered before drawing, so a broken picture is tried once and not every second.
            (_source, _cover) = (source, null);
            if (source.Length > 0)
            {
                _cover = Shrink(source);
                Outcome = "shown";
            }
            return _cover;
        }
        catch (Exception e)
        {
            // The player closed mid-call or gave something that is not a picture. Both are reported in many ways.
            Outcome = $"error: {e.GetType().Name} 0x{e.HResult:X8}";
            return null;
        }
    }

    private static async Task<byte[]> DownloadAsync(IRandomAccessStreamReference thumbnail)
    {
        using var stream = await thumbnail.OpenReadAsync();
        if (stream.Size > MaxSourceBytes) return [];
        using var bytes = new MemoryStream();
        await stream.AsStreamForRead().CopyToAsync(bytes);
        return bytes.ToArray();
    }

    /// <summary>Cuts the middle square, so a wide video preview fits too.</summary>
    private static string Shrink(byte[] source)
    {
        using var input = new MemoryStream(source);
        using var image = Image.FromStream(input);
        using var small = new Bitmap(Side, Side, PixelFormat.Format24bppRgb);
        using (var canvas = Graphics.FromImage(small))
        using (var edges = new ImageAttributes())
        {
            // Without this the resize blends the outermost pixels with black.
            edges.SetWrapMode(WrapMode.TileFlipXY);
            canvas.InterpolationMode = InterpolationMode.HighQualityBicubic;
            canvas.PixelOffsetMode = PixelOffsetMode.HighQuality;
            var side = Math.Min(image.Width, image.Height);
            canvas.DrawImage(image, new Rectangle(0, 0, Side, Side),
                (image.Width - side) / 2, (image.Height - side) / 2, side, side, GraphicsUnit.Pixel, edges);
        }
        using var output = new MemoryStream();
        using var options = new EncoderParameters(1);
        options.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, JpegQuality);
        small.Save(output, ImageCodecInfo.GetImageEncoders().First(c => c.FormatID == ImageFormat.Jpeg.Guid), options);
        return $"data:image/jpeg;base64,{Convert.ToBase64String(output.ToArray())}";
    }
}
