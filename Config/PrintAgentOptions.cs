namespace Legasys.PrintBridge.Config;

public sealed class PrintAgentOptions
{
    public const string SectionName = "PrintAgent";
    public const string ProductionBaseUrl = "https://legasys.pe";

    public string BaseUrl { get; set; } = ProductionBaseUrl;
    public string EnrollmentCode { get; set; } = "";
    public string PrinterName { get; set; } = "";
    public int PollIntervalSeconds { get; set; } = 2;
    public int HeartbeatIntervalSeconds { get; set; } = 30;
    public int PaperWidthMillimeters { get; set; } = 80;
    public int PaperHeightMillimeters { get; set; } = 297;
    public string PaperSizeName { get; set; } = "Thermal Paper(80 x 297)";
    public int RenderDpi { get; set; } = 203;

    public static bool UsesLegacyExampleUrl(string? value)
    {
        return Uri.TryCreate(value, UriKind.Absolute, out var uri)
            && uri.Host.Equals("legasys.example.com", StringComparison.OrdinalIgnoreCase);
    }

    public PrintAgentOptions Copy() => new()
    {
        BaseUrl = BaseUrl,
        EnrollmentCode = EnrollmentCode,
        PrinterName = PrinterName,
        PollIntervalSeconds = PollIntervalSeconds,
        HeartbeatIntervalSeconds = HeartbeatIntervalSeconds,
        PaperWidthMillimeters = PaperWidthMillimeters,
        PaperHeightMillimeters = PaperHeightMillimeters,
        PaperSizeName = PaperSizeName,
        RenderDpi = RenderDpi,
    };
}
