using System.Globalization;
using System.Text;

namespace Legasys.PrintBridge.Services;

/// <summary>PDFs ficticios para comprobar la calidad de la ruta PDF → driver.</summary>
public static class SampleReceiptPdfFactory
{
    public static byte[] CreateBoleta() => Create(
        "BOLETA DE VENTA ELECTRONICA",
        "B001-PRUEBA-001",
        "CLIENTE DE PRUEBA",
        "DNI: 76543210",
        "CERTIFICACION DE FIRMAS",
        "S/ 30.00");

    public static byte[] CreateFactura() => Create(
        "FACTURA ELECTRONICA",
        "F001-PRUEBA-001",
        "EMPRESA DEMO S.A.C.",
        "RUC: 20123456789",
        "COPIA CERTIFICADA FOTOCOPIA",
        "S/ 135.00");

    private static byte[] Create(
        string documentType,
        string documentNumber,
        string customer,
        string document,
        string concept,
        string total)
    {
        var content = new StringBuilder();
        Text(content, 50, 803, 10, "NOTARIA LEGASYS - PRUEBA");
        Text(content, 44, 788, 6, "DOCUMENTO FICTICIO - NO VALIDO PARA EFECTOS TRIBUTARIOS");
        Rule(content, 16, 778, 210);
        Text(content, 47, 758, 10, documentType);
        Text(content, 60, 744, 10, documentNumber);
        Rule(content, 16, 734, 210);
        Text(content, 18, 717, 7, "FECHA: 11/09/2026       HORA: 10:30:00");
        Text(content, 18, 703, 7, customer);
        Text(content, 18, 689, 7, document);
        Text(content, 18, 663, 7, "CANT  CONCEPTO                         P. UNIT.    TOTAL");
        Rule(content, 16, 656, 210);
        Text(content, 18, 641, 7, "1     " + concept);
        Text(content, 145, 627, 7, total + "  " + total);
        Rule(content, 16, 615, 210);
        Text(content, 112, 596, 9, "TOTAL: " + total);
        Text(content, 50, 570, 7, "PRUEBA DE CALIDAD - LEGASYS PRINT BRIDGE");
        Text(content, 42, 556, 7, "Comprueba que textos y lineas se vean nitidos.");
        Rule(content, 16, 545, 210);
        Text(content, 34, 527, 6, "Este comprobante contiene datos ficticios y no genera cobro.");

        return BuildPdf(content.ToString());
    }

    private static void Text(StringBuilder content, double x, double y, double size, string text)
    {
        content.AppendFormat(CultureInfo.InvariantCulture, "BT /F1 {0:0.##} Tf {1:0.##} {2:0.##} Td ({3}) Tj ET\n", size, x, y, Escape(text));
    }

    private static void Rule(StringBuilder content, double x, double y, double right)
    {
        content.AppendFormat(CultureInfo.InvariantCulture, "0.4 w {0:0.##} {1:0.##} m {2:0.##} {1:0.##} l S\n", x, y, right);
    }

    private static string Escape(string value) => value.Replace("\\", "\\\\").Replace("(", "\\(").Replace(")", "\\)");

    private static byte[] BuildPdf(string content)
    {
        var contentBytes = Encoding.ASCII.GetBytes(content);
        var objects = new[]
        {
            "<< /Type /Catalog /Pages 2 0 R >>",
            "<< /Type /Pages /Kids [3 0 R] /Count 1 >>",
            "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 226.77 841.89] /Resources << /Font << /F1 4 0 R >> >> /Contents 5 0 R >>",
            "<< /Type /Font /Subtype /Type1 /BaseFont /Courier-Bold /Encoding /WinAnsiEncoding >>",
            $"<< /Length {contentBytes.Length} >>\nstream\n{content}\nendstream",
        };

        using var stream = new MemoryStream();
        using var writer = new StreamWriter(stream, Encoding.ASCII, leaveOpen: true);
        writer.NewLine = "\n";
        writer.Write("%PDF-1.4\n");
        writer.Flush();

        var offsets = new List<long>();
        for (var index = 0; index < objects.Length; index++)
        {
            offsets.Add(stream.Position);
            writer.Write($"{index + 1} 0 obj\n{objects[index]}\nendobj\n");
            writer.Flush();
        }

        var xrefOffset = stream.Position;
        writer.Write($"xref\n0 {objects.Length + 1}\n0000000000 65535 f \n");
        foreach (var offset in offsets)
            writer.Write($"{offset.ToString("0000000000", CultureInfo.InvariantCulture)} 00000 n \n");
        writer.Write($"trailer\n<< /Size {objects.Length + 1} /Root 1 0 R >>\nstartxref\n{xrefOffset}\n%%EOF\n");
        writer.Flush();
        return stream.ToArray();
    }
}
