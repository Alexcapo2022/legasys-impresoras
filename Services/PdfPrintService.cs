using System.Drawing.Imaging;
using System.Drawing.Printing;
using System.Runtime.InteropServices;
using Docnet.Core;
using Docnet.Core.Models;
using Legasys.PrintBridge.Config;
using Microsoft.Extensions.Options;

namespace Legasys.PrintBridge.Services;

public sealed class PdfPrintService
{
    private readonly PrintAgentOptions _options;

    public PdfPrintService(IOptions<PrintAgentOptions> options) => _options = options.Value;

    public void Print(byte[] pdf, string printerName)
    {
        var bitmaps = Render(pdf);
        try
        {
            using var document = new PrintDocument
            {
                DocumentName = "Carátula de Operaciones - Legasys",
                PrintController = new StandardPrintController(),
            };
            if (!string.IsNullOrWhiteSpace(printerName)) document.PrinterSettings.PrinterName = printerName;
            if (!document.PrinterSettings.IsValid) throw new InvalidOperationException($"Impresora no disponible: {printerName}");

            document.DefaultPageSettings.PaperSize = ResolvePaperSize(document.PrinterSettings);
            document.DefaultPageSettings.Landscape = false;
            document.DefaultPageSettings.Margins = new Margins(0, 0, 0, 0);
            var page = 0;
            document.PrintPage += (_, args) =>
            {
                var image = bitmaps[page];
                var printable = args.PageSettings.PrintableArea;
                var bounds = printable.Width > 0 && printable.Height > 0
                    ? printable
                    : new RectangleF(args.PageBounds.X, args.PageBounds.Y, args.PageBounds.Width, args.PageBounds.Height);
                var scale = Math.Min((float)bounds.Width / image.Width, (float)bounds.Height / image.Height);
                var targetWidth = image.Width * scale;
                var targetHeight = image.Height * scale;
                var target = new RectangleF(
                    bounds.Left + ((bounds.Width - targetWidth) / 2f),
                    bounds.Top,
                    targetWidth,
                    targetHeight);
                var graphics = args.Graphics ?? throw new InvalidOperationException("Windows no proporcionó un contexto de impresión.");
                graphics.DrawImage(image, target);
                page++;
                args.HasMorePages = page < bitmaps.Count;
            };
            document.Print();
        }
        finally
        {
            foreach (var bitmap in bitmaps) bitmap.Dispose();
        }
    }

    private List<Bitmap> Render(byte[] pdf)
    {
        var widthPixels = Math.Max(300, (int)Math.Round(_options.PaperWidthMillimeters / 25.4 * _options.RenderDpi));
        var heightPixels = Math.Max(300, (int)Math.Round(_options.PaperHeightMillimeters / 25.4 * _options.RenderDpi));
        using var reader = DocLib.Instance.GetDocReader(pdf, new PageDimensions(widthPixels, heightPixels));
        var pages = new List<Bitmap>();
        for (var index = 0; index < reader.GetPageCount(); index++)
        {
            using var pageReader = reader.GetPageReader(index);
            var width = pageReader.GetPageWidth();
            var height = pageReader.GetPageHeight();
            var raw = pageReader.GetImage();
            var bitmap = new Bitmap(width, height, PixelFormat.Format32bppArgb);
            var data = bitmap.LockBits(new Rectangle(0, 0, width, height), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
            try { Marshal.Copy(raw, 0, data.Scan0, raw.Length); }
            finally { bitmap.UnlockBits(data); }
            pages.Add(bitmap);
        }
        if (pages.Count == 0) throw new InvalidDataException("El PDF no contiene páginas imprimibles.");
        return pages;
    }

    private PaperSize ResolvePaperSize(PrinterSettings printerSettings)
    {
        var configuredName = _options.PaperSizeName.Trim();
        if (configuredName.Length > 0)
        {
            var driverPaper = printerSettings.PaperSizes
                .Cast<PaperSize>()
                .FirstOrDefault(size => string.Equals(size.PaperName, configuredName, StringComparison.OrdinalIgnoreCase));
            if (driverPaper is not null) return driverPaper;
        }

        var widthHundredths = (int)Math.Round(_options.PaperWidthMillimeters / 25.4 * 100);
        var heightHundredths = (int)Math.Round(_options.PaperHeightMillimeters / 25.4 * 100);
        return new PaperSize("Legasys térmico", widthHundredths, heightHundredths);
    }
}
