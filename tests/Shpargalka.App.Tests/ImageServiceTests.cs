using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Shpargalka.Core.Model;
using Shpargalka.Images;

namespace Shpargalka.App.Tests;

public sealed class TempDir : IDisposable
{
    public string Path { get; } = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "shpg-app-test-" + Guid.NewGuid().ToString("N"));
    public TempDir() => Directory.CreateDirectory(Path);
    public void Dispose() { try { Directory.Delete(Path, true); } catch { } }
}

public class ImageServiceTests
{
    internal static void Sta(Action a)
    {
        Exception? err = null;
        var t = new Thread(() => { try { a(); } catch (Exception e) { err = e; } });
        t.SetApartmentState(ApartmentState.STA);
        t.Start(); t.Join();
        if (err is not null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(err).Throw();
    }

    /// <summary>Ліва половина червона, права синя.</summary>
    internal static BitmapSource MakeBitmap(int w, int h)
    {
        var px = new byte[w * h * 4];
        for (var y = 0; y < h; y++)
            for (var x = 0; x < w; x++)
            {
                var i = (y * w + x) * 4;
                if (x < w / 2) px[i + 2] = 255; else px[i] = 255;
                px[i + 3] = 255;
            }
        var b = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgra32, null, px, w * 4);
        b.Freeze();
        return b;
    }

    internal static string SavePng(string dir, int w, int h, string name = "src.png")
    {
        var path = System.IO.Path.Combine(dir, name);
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(MakeBitmap(w, h)));
        using var fs = File.Create(path);
        enc.Save(fs);
        return path;
    }

    private static (TempDir src, TempDir images, ImageService svc) Setup()
    {
        var src = new TempDir(); var images = new TempDir();
        return (src, images, new ImageService(images.Path));
    }

    [Fact]
    public void ImportFile_copies_png_and_returns_new_name() => Sta(() =>
    {
        var (src, images, svc) = Setup();
        using (src) using (images)
        {
            var name = svc.ImportFile(SavePng(src.Path, 20, 10));
            Assert.NotEqual("src.png", name);
            Assert.EndsWith(".png", name);
            Assert.True(File.Exists(System.IO.Path.Combine(images.Path, name)));
            Assert.Equal((20, 10), svc.PixelSize(name));
        }
    });

    [Fact]
    public void ImportFile_rejects_non_image() => Sta(() =>
    {
        var (src, images, svc) = Setup();
        using (src) using (images)
        {
            var fake = System.IO.Path.Combine(src.Path, "fake.png");
            File.WriteAllText(fake, "це не картинка");
            var e = Assert.Throws<ImageLoadException>(() => svc.ImportFile(fake));
            Assert.Equal(ImageService.CannotOpenMessage, e.Message);
            Assert.Empty(Directory.GetFiles(images.Path));
        }
    });

    [Fact]
    public void Load_applies_crop() => Sta(() =>
    {
        var (src, images, svc) = Setup();
        using (src) using (images)
        {
            var name = svc.ImportFile(SavePng(src.Path, 200, 100));
            var bmp = svc.Load(new Page { ImageFile = name, Crop = new CropRect(50, 0, 100, 100) }, 1000, 1000);
            Assert.Equal((100, 100), (bmp.PixelWidth, bmp.PixelHeight));
            Assert.True(bmp.IsFrozen);
            var px = new byte[4];
            bmp.CopyPixels(new Int32Rect(10, 50, 1, 1), px, 4, 0);   // з червоної частини
            Assert.Equal(255, px[2]);
            bmp.CopyPixels(new Int32Rect(90, 50, 1, 1), px, 4, 0);   // із синьої
            Assert.Equal(255, px[0]);
        }
    });

    [Fact]
    public void Load_downscales_to_max() => Sta(() =>
    {
        var (src, images, svc) = Setup();
        using (src) using (images)
        {
            var name = svc.ImportFile(SavePng(src.Path, 4000, 2000));
            var bmp = svc.Load(new Page { ImageFile = name }, 800, 800);
            Assert.Equal((800, 400), (bmp.PixelWidth, bmp.PixelHeight));
        }
    });

    [Fact]
    public void Load_does_not_upscale() => Sta(() =>
    {
        var (src, images, svc) = Setup();
        using (src) using (images)
        {
            var name = svc.ImportFile(SavePng(src.Path, 100, 50));
            var bmp = svc.Load(new Page { ImageFile = name }, 800, 800);
            Assert.Equal((100, 50), (bmp.PixelWidth, bmp.PixelHeight));
        }
    });

    [Fact]
    public void Load_missing_file_throws_ImageLoadException() => Sta(() =>
    {
        var (src, images, svc) = Setup();
        using (src) using (images)
        {
            var e = Assert.Throws<ImageLoadException>(() => svc.Load(new Page { ImageFile = "nope.png" }, 100, 100));
            Assert.Equal("Image not found: nope.png", e.Message);
        }
    });

    [Fact]
    public void Delete_removes_file() => Sta(() =>
    {
        var (src, images, svc) = Setup();
        using (src) using (images)
        {
            var name = svc.ImportFile(SavePng(src.Path, 10, 10));
            svc.Delete(name);
            Assert.False(File.Exists(System.IO.Path.Combine(images.Path, name)));
            svc.Delete("already-gone.png");
        }
    });

    private static bool ClipboardTestsEnabled => Environment.GetEnvironmentVariable("SHPG_CLIPBOARD_TESTS") == "1";

    [Fact]
    public void ImportClipboard_bitmap()
    {
        if (!ClipboardTestsEnabled) return;   // перезаписує буфер обміну користувача — лише вручну
        Sta(() =>
        {
            var (src, images, svc) = Setup();
            using (src) using (images)
            {
                Clipboard.SetImage(MakeBitmap(30, 20));
                var name = svc.ImportClipboard();
                Assert.NotNull(name);
                Assert.Equal((30, 20), svc.PixelSize(name!));
            }
        });
    }

    [Fact]
    public void ImportClipboard_file_drop_list()
    {
        if (!ClipboardTestsEnabled) return;
        Sta(() =>
        {
            var (src, images, svc) = Setup();
            using (src) using (images)
            {
                var file = SavePng(src.Path, 40, 10);
                Clipboard.SetFileDropList([file]);
                var name = svc.ImportClipboard();
                Assert.NotNull(name);
                Assert.Equal((40, 10), svc.PixelSize(name!));
            }
        });
    }

    [Fact]
    public void ImportClipboard_text_returns_null()
    {
        if (!ClipboardTestsEnabled) return;
        Sta(() =>
        {
            var (src, images, svc) = Setup();
            using (src) using (images)
            {
                Clipboard.SetText("просто текст");
                Assert.Null(svc.ImportClipboard());
            }
        });
    }
}

public class ImageServiceDeleteSafetyTests
{
    [Fact]
    public void Delete_refuses_files_outside_images_dir()
    {
        using var images = new TempDir(); using var other = new TempDir();
        var outside = System.IO.Path.Combine(other.Path, "keys.png");
        File.WriteAllText(outside, "x");
        var svc = new ImageService(images.Path);
        svc.Delete(outside);
        svc.Delete(System.IO.Path.Combine("..", System.IO.Path.GetFileName(other.Path), "keys.png"));
        Assert.True(File.Exists(outside));
    }
}

public class CaptureGateTests
{
    [Fact]
    public void Switching_capture_owner_keeps_capture_on()
    {
        var engine = new Shpargalka.Core.Keys.HotkeyEngine(() => new("", "", false));
        object a = new(), b = new();
        Shpargalka.Settings.CaptureGate.Begin(engine, a);
        Shpargalka.Settings.CaptureGate.Begin(engine, b);   // клік у друге поле
        Shpargalka.Settings.CaptureGate.End(engine, a);     // перше втратило фокус
        Assert.True(engine.CaptureMode);
        Shpargalka.Settings.CaptureGate.End(engine, b);
        Assert.False(engine.CaptureMode);
    }
}
