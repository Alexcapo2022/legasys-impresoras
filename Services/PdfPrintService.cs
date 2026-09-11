using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Printing;
using System.Runtime.InteropServices;
using Docnet.Core;
using Docnet.Core.Models;
using Legasys.PrintBridge.Config;
using Microsoft.Extensions.Options;

namespace Legasys.PrintBridge.Services;

/// <summary>
/// Imprime PDF térmico respetando la resolución y el área imprimible que expone
/// el driver seleccionado. Los rollos de 80 mm normalmente imprimen ~72 mm;
/// renderizar a 80 mm y reducir después suaviza el texto térmico.
/// </summary>
public sealed class PdfPrintService
{
    private readonly PrintAgentOptions _options;

    public PdfPrintService(IOptions<PrintAgentOptions> options) => _options = options.Value;

    public void Print(byte[] pdf, string printerName, string documentName = "Comprobante - Legasys Print Bridge")
    {
        if (pdf is null || pdf.Length == 0) throw new InvalidDataException("No se recibió un PDF imprimible.");

        using var document = new PrintDocument
        {
            DocumentName = documentName,
            PrintController = new StandardPrintController(),
        };
        if (!string.IsNullOrWhiteSpace(printerName)) document.PrinterSettings.PrinterName = printerName;
        if (!document.PrinterSettings.IsValid) throw new InvalidOperationException($"Impresora no disponible: {printerName}");

        document.DefaultPageSettings.PaperSize = ResolvePaperSize(document.PrinterSettings);
        document.DefaultPageSettings.Landscape = false;
        document.DefaultPageSettings.Margins = new Margins(0, 0, 0, 0);

        var pageCount = GetPageCount(pdf);
        var page = 0;
        document.PrintPage += (_, args) =>
        {
            var graphics = args.Graphics ?? throw new InvalidOperationException("Windows no proporcionó un contexto de impresión.");
            var printableArea = ResolvePrintableArea(args);
            var renderSize = ResolveRenderSize(printableArea, graphics);

            using var image = RenderPage(pdf, page, renderSize);
            var target = ResolveTarget(printableArea, image, graphics);

            // El bitmap ya tiene un píxel por punto físico del driver. Evitamos
            // la interpolación bilineal que volvía borrosos los comprobantes.
            graphics.InterpolationMode = InterpolationMode.NearestNeighbor;
            graphics.PixelOffsetMode = PixelOffsetMode.Half;
            graphics.SmoothingMode = SmoothingMode.None;
            graphics.CompositingQuality = CompositingQuality.HighSpeed;
            graphics.DrawImage(image, target);

            page++;
            args.HasMorePages = page < pageCount;
        };
        document.Print();
    }

    private int GetPageCount(byte[] pdf)
    {
        using var reader = DocLib.Instance.GetDocReader(pdf, new PageDimensions(300, 300));
        var pageCount = reader.GetPageCount();
        if (pageCount <= 0) throw new InvalidDataException("El PDF no contiene páginas imprimibles.");
        return pageCount;
    }

    private Bitmap RenderPage(byte[] pdf, int pageIndex, Size dimensions)
    {
        using var reader = DocLib.Instance.GetDocReader(pdf, new PageDimensions(dimensions.Width, dimensions.Height));
        if (pageIndex < 0 || pageIndex >= reader.GetPageCount())
            throw new InvalidDataException("El PDF cambió mientras se preparaba la impresión.");

        using var pageReader = reader.GetPageReader(pageIndex);
        var width = pageReader.GetPageWidth();
        var height = pageReader.GetPageHeight();
        var raw = pageReader.GetImage();
        var bitmap = new Bitmap(width, height, PixelFormat.Format32bppArgb);
        var data = bitmap.LockBits(new Rectangle(0, 0, width, height), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
        try { Marshal.Copy(raw, 0, data.Scan0, raw.Length); }
        finally { bitmap.UnlockBits(data); }
        return bitmap;
    }

    private static RectangleF ResolvePrintableArea(PrintPageEventArgs args)
    {
        var printable = args.PageSettings.PrintableArea;
        return printable.Width > 0 && printable.Height > 0
            ? printable
            : new RectangleF(args.PageBounds.X, args.PageBounds.Y, args.PageBounds.Width, args.PageBounds.Height);
    }

    private Size ResolveRenderSize(RectangleF printableArea, Graphics graphics)
    {
        var dpiX = graphics.DpiX > 0 ? graphics.DpiX : _options.RenderDpi;
        var dpiY = graphics.DpiY > 0 ? graphics.DpiY : _options.RenderDpi;
        var maxWidth = Math.Max(1, (int)Math.Round(printableArea.Width / 100f * dpiX));
        var maxHeight = Math.Max(1, (int)Math.Round(printableArea.Height / 100f * dpiY));

        // Se preserva la proporción del PDF térmico configurado (80 x 297),
        // pero se usa el ancho real que el driver permite imprimir.
        var sourceWidth = Math.Max(1, _options.PaperWidthMillimeters);
        var sourceHeight = Math.Max(1, _options.PaperHeightMillimeters);
        var width = maxWidth;
        var height = Math.Max(1, (int)Math.Round(width * sourceHeight / (double)sourceWidth));
        if (height <= maxHeight) return new Size(width, height);

        height = maxHeight;
        width = Math.Max(1, (int)Math.Round(height * sourceWidth / (double)sourceHeight));
        return new Size(width, height);
    }

    private static RectangleF ResolveTarget(RectangleF printableArea, Image image, Graphics graphics)
    {
        var dpiX = graphics.DpiX > 0 ? graphics.DpiX : 100f;
        var dpiY = graphics.DpiY > 0 ? graphics.DpiY : 100f;
        var width = image.Width / dpiX * 100f;
        var height = image.Height / dpiY * 100f;
        return new RectangleF(
            printableArea.Left + ((printableArea.Width - width) / 2f),
            printableArea.Top,
            width,
            height);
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
