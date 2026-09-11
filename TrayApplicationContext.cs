using System.Diagnostics;
using Legasys.PrintBridge.Config;
using Legasys.PrintBridge.Forms;
using Legasys.PrintBridge.Services;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Legasys.PrintBridge;

public sealed class TrayApplicationContext : ApplicationContext
{
    private readonly NotifyIcon _icon;
    private readonly Icon _appIcon;
    private readonly ToolStripMenuItem _statusItem;
    private readonly AgentStatus _status;
    private readonly PrintAgentOptions _options;
    private readonly UserSettingsStore _settings;
    private readonly CredentialStore _credentials;
    private readonly PdfPrintService _pdfPrinter;
    private readonly ILogger<TrayApplicationContext> _logger;
    private readonly System.Windows.Forms.Timer _statusTimer;
    private string _lastStatus = string.Empty;
    private bool _connectedNotificationShown;

    public TrayApplicationContext(
        AgentStatus status,
        IOptions<PrintAgentOptions> options,
        UserSettingsStore settings,
        CredentialStore credentials,
        PdfPrintService pdfPrinter,
        ILogger<TrayApplicationContext> logger)
    {
        _status = status;
        _options = options.Value;
        _settings = settings;
        _credentials = credentials;
        _pdfPrinter = pdfPrinter;
        _logger = logger;
        _statusItem = new ToolStripMenuItem("Iniciando…") { Enabled = false };

        var menu = new ContextMenuStrip
        {
            ShowImageMargin = false,
            Font = new Font("Segoe UI", 9.25f),
        };
        menu.Items.Add(_statusItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Configurar agente…", null, (_, _) => OpenSettings());
        menu.Items.Add("Imprimir prueba", null, (_, _) => PrintTest());
        menu.Items.Add("Imprimir boleta y factura de prueba", null, (_, _) => PrintReceiptTests());
        menu.Items.Add("Abrir datos locales", null, (_, _) => OpenDataDirectory());
        menu.Items.Add("Abrir registros", null, (_, _) => OpenLogsDirectory());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Salir", null, (_, _) => ExitThread());
        menu.Opening += (_, _) => _statusItem.Text = _status.Text;

        _appIcon = Icon.ExtractAssociatedIcon(Environment.ProcessPath ?? Application.ExecutablePath)
            ?? SystemIcons.Application;
        _icon = new NotifyIcon
        {
            Icon = _appIcon,
            Text = "Legasys Print Bridge",
            ContextMenuStrip = menu,
            Visible = true,
        };
        _icon.DoubleClick += (_, _) => OpenSettings();
        _icon.ShowBalloonTip(
            2400,
            "Legasys Print Bridge",
            "Agente iniciado. Verificando conexión con Legasys…",
            ToolTipIcon.Info);

        _statusTimer = new System.Windows.Forms.Timer { Interval = 750 };
        _statusTimer.Tick += (_, _) => RefreshStatus();
        _statusTimer.Start();
    }

    protected override void ExitThreadCore()
    {
        _statusTimer.Stop();
        _statusTimer.Dispose();
        _icon.Visible = false;
        _icon.Dispose();
        _appIcon.Dispose();
        base.ExitThreadCore();
    }

    private void RefreshStatus()
    {
        var current = _status.Text;
        _statusItem.Text = current;
        _icon.Text = TrimNotifyText($"Legasys Print Bridge · {current}");
        if (string.Equals(current, _lastStatus, StringComparison.Ordinal)) return;
        _lastStatus = current;

        if (!_connectedNotificationShown
            && (current.StartsWith("Conectado", StringComparison.OrdinalIgnoreCase)
                || current.StartsWith("Enlazado", StringComparison.OrdinalIgnoreCase)))
        {
            _connectedNotificationShown = true;
            _icon.ShowBalloonTip(2200, "Print Bridge conectado", current, ToolTipIcon.Info);
        }
        else if (current.Contains(" impreso", StringComparison.OrdinalIgnoreCase))
        {
            _icon.ShowBalloonTip(2200, "Impresión completada", current, ToolTipIcon.Info);
        }
        else if (current.StartsWith("Error al imprimir", StringComparison.OrdinalIgnoreCase))
        {
            _icon.ShowBalloonTip(3000, "No se pudo imprimir", current, ToolTipIcon.Error);
        }
    }

    private void OpenSettings()
    {
        using var form = new AgentSetupForm(
            _settings.Load(_options),
            !string.IsNullOrWhiteSpace(_credentials.LoadToken()));
        if (form.ShowDialog() != DialogResult.OK) return;

        _settings.Save(form.Result);
        if (form.ShouldResetCredential) _credentials.DeleteToken();
        _icon.ShowBalloonTip(
            2000,
            "Configuración guardada",
            "Print Bridge se reiniciará para aplicar los cambios.",
            ToolTipIcon.Info);
        RestartApplication();
    }

    private void PrintTest()
    {
        try
        {
            var options = _settings.Load(_options);
            var printer = string.IsNullOrWhiteSpace(options.PrinterName)
                ? new System.Drawing.Printing.PrinterSettings().PrinterName
                : options.PrinterName;
            PrinterTestService.Print(
                printer,
                options.PaperSizeName,
                options.PaperWidthMillimeters,
                options.PaperHeightMillimeters);
            _logger.LogInformation("Impresión de prueba enviada a {PrinterName}", printer);
            _icon.ShowBalloonTip(2200, "Prueba enviada", $"Impresora: {printer}", ToolTipIcon.Info);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Falló la impresión de prueba");
            _icon.ShowBalloonTip(3200, "No se pudo imprimir la prueba", ex.Message, ToolTipIcon.Error);
        }
    }

    private void PrintReceiptTests()
    {
        try
        {
            var options = _settings.Load(_options);
            var printer = string.IsNullOrWhiteSpace(options.PrinterName)
                ? new System.Drawing.Printing.PrinterSettings().PrinterName
                : options.PrinterName;
            _pdfPrinter.Print(
                SampleReceiptPdfFactory.CreateBoleta(),
                printer,
                "Prueba de boleta - Legasys Print Bridge");
            _pdfPrinter.Print(
                SampleReceiptPdfFactory.CreateFactura(),
                printer,
                "Prueba de factura - Legasys Print Bridge");
            _logger.LogInformation("Pruebas PDF de boleta y factura enviadas a {PrinterName}", printer);
            _icon.ShowBalloonTip(2400, "Pruebas enviadas", "Boleta y factura ficticias enviadas a la impresora.", ToolTipIcon.Info);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Fallaron las pruebas PDF de comprobantes");
            _icon.ShowBalloonTip(3200, "No se pudieron imprimir las pruebas", ex.Message, ToolTipIcon.Error);
        }
    }

    private void RestartApplication()
    {
        var executable = Environment.ProcessPath ?? Application.ExecutablePath;
        Process.Start(new ProcessStartInfo(executable) { UseShellExecute = true });
        ExitThread();
    }

    private static void OpenDataDirectory()
    {
        var directory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Legasys", "PrintBridge");
        Directory.CreateDirectory(directory);
        Process.Start(new ProcessStartInfo("explorer.exe", directory) { UseShellExecute = true });
    }

    private static void OpenLogsDirectory()
    {
        var directory = DailyFileLoggerProvider.ResolveLogsDirectory();
        Directory.CreateDirectory(directory);
        Process.Start(new ProcessStartInfo("explorer.exe", directory) { UseShellExecute = true });
    }

    private static string TrimNotifyText(string value) => value.Length <= 63 ? value : value[..63];
}
