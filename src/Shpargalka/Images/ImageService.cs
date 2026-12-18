using System.Collections.Specialized;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Shpargalka.Core.Geometry;
using Shpargalka.Core.Model;

namespace Shpargalka.Images;

public sealed class ImageLoadException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>Картинки шпаргалок: імпорт у теку даних, обрізання і зменшення для показу (WIC).</summary>
public sealed class ImageService(string imagesDir)
{
    public const string CannotOpenMessage =
        "Could not open the image. If it is a WebP file, install “WebP Image Extensions” from the Microsoft Store.";

    private static readonly string[] ImageExtensions = [".png", ".jpg", ".jpeg", ".bmp", ".webp", ".gif", ".tif", ".tiff"];

    public string ImagesDir { get; } = imagesDir;

    public static bool LooksLikeImage(string path) =>
        ImageExtensions.Contains(Path.GetExtension(path).ToLowerInvariant());

    public string ImportFile(string path)
    {
        var ext = Path.GetExtension(path).ToLowerInvariant();
        if (ext.Length == 0) ext = ".png";
        var name = Guid.NewGuid().ToString("N") + ext;
        var target = Path.Combine(ImagesDir, name);
        Directory.CreateDirectory(ImagesDir);
        File.Copy(path, target);
        try { Decode(target); }
        catch { File.Delete(target); throw; }
        return name;
    }

    /// <summary>Картинка з буфера (PNG, растр або файл із Провідника); null, якщо там не картинка.</summary>
    public string? ImportClipboard()
    {
        if (Clipboard.ContainsData("PNG") && Clipboard.GetData("PNG") is MemoryStream png)
            return SaveNew(png.ToArray());
        if (Clipboard.ContainsImage() && Clipboard.GetImage() is { } img)
        {
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(img));
            using var ms = new MemoryStream();
            enc.Save(ms);
            return SaveNew(ms.ToArray());
        }
        if (Clipboard.ContainsFileDropList())
        {
            StringCollection files = Clipboard.GetFileDropList();
            foreach (var f in files)
                if (f is not null && LooksLikeImage(f) && File.Exists(f)) return ImportFile(f);
        }
        return null;
    }

    private string SaveNew(byte[] bytes)
    {
        var name = Guid.NewGuid().ToString("N") + ".png";
        var target = Path.Combine(ImagesDir, name);
        File.WriteAllBytes(target, bytes);
        try { Decode(target); }
        catch { File.Delete(target); throw; }
        return name;
    }

    public (int W, int H) PixelSize(string file)
    {
        var f = Decode(Path.Combine(ImagesDir, file));
        return (f.PixelWidth, f.PixelHeight);
    }

    public BitmapSource Load(Page page, int maxW, int maxH)
    {
        BitmapSource bmp = Decode(Path.Combine(ImagesDir, page.ImageFile));
        if (page.Crop is { } c)
        {
            var r = PlacementMath.ClampCrop(c, bmp.PixelWidth, bmp.PixelHeight);
            bmp = new CroppedBitmap(bmp, new Int32Rect(r.X, r.Y, r.W, r.H));
        }
        var scale = Math.Min(1.0, Math.Min((double)maxW / bmp.PixelWidth, (double)maxH / bmp.PixelHeight));
        if (scale < 1.0) bmp = new TransformedBitmap(bmp, new ScaleTransform(scale, scale));
        // Перемальовуємо в готовий растр, щоб при показі не декодувати і не масштабувати знову.
        var result = new FormatConvertedBitmap(bmp, PixelFormats.Pbgra32, null, 0);
        var wb = new WriteableBitmap(result);
        wb.Freeze();
        return wb;
    }

    public void Delete(string file)
    {
        var full = Path.GetFullPath(Path.Combine(ImagesDir, file));
        var root = Path.GetFullPath(ImagesDir).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        if (!full.StartsWith(root, StringComparison.OrdinalIgnoreCase)) return;   // чужі файли не видаляємо
        try { File.Delete(full); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    private static BitmapFrame Decode(string path)
    {
        if (!File.Exists(path)) throw new ImageLoadException("Image not found: " + Path.GetFileName(path));
        try
        {
            using var fs = File.OpenRead(path);
            var dec = BitmapDecoder.Create(fs, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
            var frame = dec.Frames[0];
            frame.Freeze();
            return frame;
        }
        catch (Exception e) when (e is NotSupportedException or FileFormatException or ArgumentException or IOException or InvalidOperationException or System.Runtime.InteropServices.COMException)
        {
            throw new ImageLoadException(CannotOpenMessage, e);
        }
    }
}
