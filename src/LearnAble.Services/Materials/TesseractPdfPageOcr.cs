using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using LearnAble.BE.Services.Exceptions;

namespace LearnAble.BE.Services.Materials;

public sealed class TesseractPdfPageOcr : IPdfPageOcr
{
    // Bound concurrent native processes across requests in this API instance.
    private static readonly SemaphoreSlim Slots = new(2);

    public async Task<string> ReadPageAsync(byte[] pdf, int pageNumber, CancellationToken ct)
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
            await File.WriteAllBytesAsync(source, pdf, timeout.Token);
            var number = pageNumber.ToString(CultureInfo.InvariantCulture);
            await RunAsync("pdftoppm", ["-f", number, "-l", number, "-singlefile", "-scale-to", "3000", "-gray", "-png", source, image], timeout.Token);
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
            throw new InvalidRequestException("PDF OCR is unavailable. Install Poppler and Tesseract with Vietnamese and English language data, or use the supplied Docker image.");
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new InvalidRequestException("PDF OCR timed out. Split the PDF into smaller files and retry.");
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
                throw new InvalidRequestException("PDF OCR failed. Check OCR tools/language data or try a clearer PDF.");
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
