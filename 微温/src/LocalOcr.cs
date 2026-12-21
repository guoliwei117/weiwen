using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Threading;
using System.Threading.Tasks;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using Windows.Storage.Streams;

namespace WeiWen
{
    // Captured pixels remain on the worker, separate from the optional lower-resolution API image.
    internal static class LocalOcr
    {
        public static string Languages()
        {
            try { return string.Join(", ", OcrEngine.AvailableRecognizerLanguages.Select(l => l.LanguageTag)); }
            catch { return ""; }
        }

        public static async Task<string> ReadAsync(byte[] png, CancellationToken cancel) =>
            (await ScanAsync(png,cancel).ConfigureAwait(false)).Page;

        static OcrEngine Engine()
        {
            var zh = OcrEngine.AvailableRecognizerLanguages.FirstOrDefault(l => l.LanguageTag.StartsWith("zh"));
            var ocr = zh == null ? OcrEngine.TryCreateFromUserProfileLanguages() : OcrEngine.TryCreateFromLanguage(zh);
            return ocr??throw new InvalidOperationException("缺少 Windows 文字识别语言包");
        }
        public static async Task<Reading> ScanAsync(Snapshot snapshot,CancellationToken cancel)
        {
            cancel.ThrowIfCancellationRequested();
            if(snapshot.LocalPixels==null)return await ScanAsync(snapshot.Png,cancel).ConfigureAwait(false);
            using(var bitmap=SoftwareBitmap.CreateCopyFromBuffer(snapshot.LocalPixels.AsBuffer(),BitmapPixelFormat.Bgra8,
                snapshot.PixelWidth,snapshot.PixelHeight,BitmapAlphaMode.Ignore))
            {
                snapshot.ReleasePixels();
                return await Recognize(bitmap,cancel).ConfigureAwait(false);
            }
        }
        public static async Task<Reading> ScanAsync(byte[] png, CancellationToken cancel)
        {
            using (var stream = new InMemoryRandomAccessStream())
            {
                await stream.WriteAsync(png.AsBuffer()).AsTask(cancel).ConfigureAwait(false);
                stream.Seek(0);
                var decoder = await BitmapDecoder.CreateAsync(stream).AsTask(cancel).ConfigureAwait(false);
                using (var bmp = await decoder.GetSoftwareBitmapAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Ignore).AsTask(cancel).ConfigureAwait(false))
                    return await Recognize(bmp,cancel).ConfigureAwait(false);
            }
        }
        static async Task<Reading> Recognize(SoftwareBitmap bmp,CancellationToken cancel)
        {
            var result = await Engine().RecognizeAsync(bmp).AsTask(cancel).ConfigureAwait(false);
            var rows=result.Lines.Select(l=>new {
                Text=l.Text,
                Y=l.Words.Count==0?0:l.Words[0].BoundingRect.Y/bmp.PixelHeight,
                X=l.Words.Count==0?0:l.Words[0].BoundingRect.X/bmp.PixelWidth,
                Right=l.Words.Count==0?0:l.Words[l.Words.Count-1].BoundingRect.Right/bmp.PixelWidth,
                H=l.Words.Count==0?0:l.Words[0].BoundingRect.Height/bmp.PixelHeight
            }).ToArray();
            var subtitles=rows.Where(l=>l.Y>=.56&&l.Y<=.966 && l.H>.012 && l.X<.51 && l.Right>.34 && l.Right-l.X>.081)
                .OrderByDescending(l=>l.Y+l.H*5-Math.Abs(l.X+l.Right-.96)*.28).Take(3).OrderBy(l=>l.Y);
            return new Reading(string.Join("\n",rows.Select(l=>l.Text)),string.Join("\n",subtitles.Select(l=>l.Text)));
        }
    }
}
