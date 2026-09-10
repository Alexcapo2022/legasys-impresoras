using System.Drawing.Drawing2D;
using System.Drawing.Printing;

namespace Legasys.PrintBridge.Services;

public static class PrinterTestService
{
    public static void Print(
        string printerName,
        string paperSizeName,
        int paperWidthMillimeters,
        int paperHeightMillimeters)
    {
        using var document = new PrintDocument
        {
            DocumentName = "Prueba de impresión - Legasys Print Bridge",
            PrintController = new StandardPrintController(),
        };
        document.PrinterSettings.PrinterName = printerName;
        if (!document.PrinterSettings.IsValid)
            throw new InvalidOperationException($"La impresora no está disponible: {printerName}");

        document.DefaultPageSettings.PaperSize = ResolvePaperSize(
            document.PrinterSettings,
            paperSizeName,
            paperWidthMillimeters,
            paperHeightMillimeters);
        document.DefaultPageSettings.Margins = new Margins(6, 6, 6, 6);
        document.DefaultPageSettings.Landscape = false;

        document.PrintPage += (_, args) =>
        {
            var graphics = args.Graphics ?? throw new InvalidOperationException("Windows no proporcionó un contexto de impresión.");
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var bounds = args.MarginBounds;
            using var navy = new SolidBrush(Color.FromArgb(16, 45, 82));
            using var teal = new SolidBrush(Color.FromArgb(81, 171, 181));
            using var muted = new SolidBrush(Color.FromArgb(70, 85, 98));
            using var titleFont = new Font("Segoe UI", 14, FontStyle.Bold);
            using var subtitleFont = new Font("Segoe UI", 9, FontStyle.Bold);
            using var bodyFont = new Font("Segoe UI", 8);
            using var linePen = new Pen(Color.FromArgb(81, 171, 181), 1.5f);
            using var centered = new StringFormat { Alignment = StringAlignment.Center };

            var centerX = bounds.Left + (bounds.Width / 2f);
            graphics.DrawString("LEGASYS", titleFont, navy, centerX, bounds.Top + 8, centered);
            graphics.DrawString("PRINT BRIDGE", subtitleFont, teal, centerX, bounds.Top + 34, centered);
            graphics.DrawLine(linePen, bounds.Left + 8, bounds.Top + 58, bounds.Right - 8, bounds.Top + 58);
            graphics.DrawString("Impresora configurada correctamente", bodyFont, muted, centerX, bounds.Top + 70, centered);
            graphics.DrawString(printerName, subtitleFont, navy, centerX, bounds.Top + 91, centered);
            graphics.DrawString(DateTime.Now.ToString("dd/MM/yyyy HH:mm:ss"), bodyFont, muted, centerX, bounds.Top + 116, centered);
            graphics.DrawLine(linePen, bounds.Left + 8, bounds.Top + 142, bounds.Right - 8, bounds.Top + 142);
            graphics.DrawString("Lista para imprimir desde Legasys", bodyFont, navy, centerX, bounds.Top + 154, centered);
            args.HasMorePages = false;
        };

        document.Print();
    }

    private static PaperSize ResolvePaperSize(
        PrinterSettings printerSettings,
        string paperSizeName,
        int widthMillimeters,
        int heightMillimeters)
    {
        if (!string.IsNullOrWhiteSpace(paperSizeName))
        {
            var configured = printerSettings.PaperSizes
                .Cast<PaperSize>()
                .FirstOrDefault(item => string.Equals(item.PaperName, paperSizeName, StringComparison.OrdinalIgnoreCase));
            if (configured is not null) return configured;
        }

        return new PaperSize(
            "Legasys térmico",
            (int)Math.Round(widthMillimeters / 25.4 * 100),
            (int)Math.Round(heightMillimeters / 25.4 * 100));
    }
}
