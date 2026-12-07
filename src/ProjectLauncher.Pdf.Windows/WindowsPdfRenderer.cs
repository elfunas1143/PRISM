using ProjectLauncher.Core;
using Windows.Data.Pdf;
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;

namespace ProjectLauncher.Pdf.Windows;

public sealed class WindowsPdfRenderer : IManualRenderer
{
    public bool CanOpen(string extension) => extension.Equals(".pdf", StringComparison.OrdinalIgnoreCase);

    public IManualDocument Open(Stream source)
    {
        var input = source.AsRandomAccessStream();
        try
        {
            var pdf = Task.Run(async () => await PdfDocument.LoadFromStreamAsync(input)).GetAwaiter().GetResult();
            return new Document(pdf, input);
        }
        catch (Exception error)
        {
            input.Dispose();
            throw new InvalidDataException("Unable to open PDF document.", error);
        }
    }

    private sealed class Document(PdfDocument pdf, IRandomAccessStream input) : IManualDocument
    {
        public int PageCount { get; } = checked((int)pdf.PageCount);

        public PresentationImage? RenderPage(int index, int maxSide)
        {
            try
            {
                return Task.Run(async () =>
                {
                    using var page = pdf.GetPage((uint)index);
                    var size = page.Size;
                    double scale = maxSide / Math.Max(size.Width, size.Height);
                    using var output = new InMemoryRandomAccessStream();
                    await page.RenderToStreamAsync(output, new PdfPageRenderOptions
                    {
                        BitmapEncoderId = BitmapEncoder.PngEncoderId,
                        DestinationWidth = (uint)Math.Max(1, Math.Round(size.Width * scale)),
                        DestinationHeight = (uint)Math.Max(1, Math.Round(size.Height * scale))
                    });
                    if (output.Size is 0 or > ResourceStore.MaxPresentationImageBytes)
                        return null;
                    output.Seek(0);
                    using var stream = output.AsStreamForRead();
                    var bytes = new byte[(int)output.Size];
                    await stream.ReadExactlyAsync(bytes);
                    return new PresentationImage(".png", bytes);
                }).GetAwaiter().GetResult();
            }
            catch (Exception error) when (error is IOException or ArgumentException or System.Runtime.InteropServices.ExternalException)
            {
                return null;
            }
        }

        public void Dispose() => input.Dispose();
    }
}
