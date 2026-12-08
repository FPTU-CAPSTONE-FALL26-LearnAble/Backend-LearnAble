using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using LearnAble.BE.Services.Exceptions;

namespace LearnAble.BE.Services.Materials;

public sealed class TesseractPdfPageOcr : IPdfPageOcr, IImageOcr
{
    // Bound concurrent native processes across requests in this API instance.
    private static readonly SemaphoreSlim Slots = new(2);

    public async Task<string> ReadPageAsync(byte[] pdf, int pageNumber, CancellationToken ct)
        => await ReadAsync(pdf, pageNumber, ct);

    public async Task<string> ReadImageAsync(byte[] image, CancellationToken ct)
        => await ReadAsync(image, null, ct);

    private static async Task<string> ReadAsync(byte[] bytes, int? pageNumber, CancellationToken ct)
    {
        await Slots.WaitAsync(ct);
        var directory = Path.Combine(Path.GetTempPath(), $"learnable-ocr-{Guid.NewGuid():N}");
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(45));
        try
        {
            Directory.CreateDirectory(directory);
            var source = Path.Combine(directory, "source.pdf");
            var image = Path.Combine(directory, "page");
            var output = Path.Combine(directory, "text");
            if (pageNumber.HasValue)
            {
                await File.WriteAllBytesAsync(source, bytes, timeout.Token);
                var number = pageNumber.Value.ToString(CultureInfo.InvariantCulture);
                await RunAsync("pdftoppm", ["-f", number, "-l", number, "-singlefile", "-scale-to", "3000", "-gray", "-png", source, image], timeout.Token);
            }
            else
            {
                // Decode only bounded raster images. Re-encode to PNG; never pass Office vectors or paths to native tools.
                using var data = SkiaSharp.SKData.CreateCopy(bytes);
                using var codec = SkiaSharp.SKCodec.Create(data);
                if (codec is null || codec.Info.Width <= 0 || codec.Info.Height <= 0 ||
                    codec.Info.Width > 12000 || codec.Info.Height > 12000 || (long)codec.Info.Width * codec.Info.Height > 25_000_000)
                {
                    throw new InvalidRequestException("PPTX OCR requires a supported raster image of at most 25 million pixels and 12000 pixels per side.");
                }
                using var bitmap = SkiaSharp.SKBitmap.Decode(codec);
                if (bitmap is null) { throw new InvalidRequestException("PPTX OCR image is invalid."); }
                using var encoded = bitmap.Encode(SkiaSharp.SKEncodedImageFormat.Png, 100);
                await File.WriteAllBytesAsync(image + ".png", encoded.ToArray(), timeout.Token);
            }
            await RunAsync("tesseract", [image + ".png", output, "-l", "vie+eng", "--psm", "3", "txt"], timeout.Token);
            var path = output + ".txt";
            if (new FileInfo(path).Length > 400000)
            {
                throw new InvalidRequestException("OCR page exceeds the text limit.");
            }
            var text = await File.ReadAllTextAsync(path, Encoding.UTF8, timeout.Token);
            if (text.Length > 100000)
            {
                throw new InvalidRequestException("OCR page exceeds the text limit.");
            }
            return text.Trim().Normalize(NormalizationForm.FormC);
        }
        catch (Win32Exception)
        {
            throw new InvalidRequestException("Document OCR is unavailable. Install Poppler and Tesseract with Vietnamese and English language data, or use the supplied Docker image.");
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new InvalidRequestException("Document OCR timed out. Split the document into smaller files and retry.");
        }
        finally
        {
            try { if (Directory.Exists(directory)) { Directory.Delete(directory, true); } }
            finally { Slots.Release(); }
        }
    }

    private static async Task RunAsync(string command, string[] arguments, CancellationToken ct)
    {
        using var process = new Process
        {
            StartInfo = new ProcessStartInfo(command)
            {
                UseShellExecute = false, CreateNoWindow = true,
                RedirectStandardOutput = true, RedirectStandardError = true
            }
        };
        process.StartInfo.Environment["OMP_THREAD_LIMIT"] = "1";
        foreach (var argument in arguments) { process.StartInfo.ArgumentList.Add(argument); }
        process.Start();
        try
        {
            // Drain without retaining native diagnostics or document content in logs/memory.
            var stdout = process.StandardOutput.BaseStream.CopyToAsync(Stream.Null, ct);
            var stderr = process.StandardError.BaseStream.CopyToAsync(Stream.Null, ct);
            await Task.WhenAll(stdout, stderr, process.WaitForExitAsync(ct));
            if (process.ExitCode != 0)
            {
                throw new InvalidRequestException("Document OCR failed. Check OCR tools/language data or try a clearer image.");
            }
        }
        finally
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
                await process.WaitForExitAsync(CancellationToken.None);
            }
        }
    }
}
