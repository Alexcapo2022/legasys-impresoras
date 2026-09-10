using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Drawing.Printing;
using System.Reflection;
using Legasys.PrintBridge.Config;
using Legasys.PrintBridge.Services;

namespace Legasys.PrintBridge.Forms;

public sealed class AgentSetupForm : Form
{
    private static readonly Color Navy = Color.FromArgb(16, 45, 82);
    private static readonly Color Slate = Color.FromArgb(47, 75, 89);
    private static readonly Color Teal = Color.FromArgb(81, 171, 181);
    private static readonly Color Paper = Color.FromArgb(232, 239, 241);
    private static readonly Color Border = Color.FromArgb(216, 228, 230);
    private static readonly Color Muted = Color.FromArgb(101, 119, 138);

    private readonly bool _alreadyEnrolled;
    private readonly string _originalBaseUrl;
    private readonly TextBox _baseUrl = new();
    private readonly TextBox _enrollmentCode = new();
    private readonly ComboBox _printer = new();
    private readonly ComboBox _paperSize = new();
    private readonly Label _feedback = new();
    private readonly Button _saveButton = new();
    private readonly PictureBox _brand = new();

    public PrintAgentOptions Result { get; private set; }

    public bool ShouldResetCredential { get; private set; }

    public AgentSetupForm(PrintAgentOptions options, bool alreadyEnrolled)
    {
        _alreadyEnrolled = alreadyEnrolled;
        _originalBaseUrl = options.BaseUrl.Trim();
        Result = options.Copy();

        Text = "Configurar Legasys Print Bridge";
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(720, 620);
        MinimumSize = new Size(660, 580);
        BackColor = Paper;
        Font = new Font("Segoe UI", 9.5f);
        AutoScaleMode = AutoScaleMode.Dpi;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = true;

        try
        {
            Icon = Icon.ExtractAssociatedIcon(Environment.ProcessPath ?? Application.ExecutablePath);
        }
        catch
        {
            Icon = SystemIcons.Application;
        }

        BuildLayout(options);
        LoadPrinters(options.PrinterName, options.PaperSizeName);
    }

    public static bool HasValidServerUrl(string value)
    {
        if (!Uri.TryCreate(value.Trim(), UriKind.Absolute, out var uri)) return false;
        if (uri.Scheme == Uri.UriSchemeHttps) return true;
        return uri.Scheme == Uri.UriSchemeHttp && uri.IsLoopback;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _brand.Image?.Dispose();
        base.Dispose(disposing);
    }

    private void BuildLayout(PrintAgentOptions options)
    {
        var shell = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            BackColor = Paper,
            Margin = Padding.Empty,
            Padding = Padding.Empty,
        };
        shell.RowStyles.Add(new RowStyle(SizeType.Absolute, 132));
        shell.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        shell.RowStyles.Add(new RowStyle(SizeType.Absolute, 76));
        Controls.Add(shell);

        shell.Controls.Add(BuildHeader(), 0, 0);
        shell.Controls.Add(BuildBody(options), 0, 1);
        shell.Controls.Add(BuildFooter(), 0, 2);
    }

    private Control BuildHeader()
    {
        var header = new GradientPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(28, 22, 28, 18),
        };
        _brand.Image = LoadBrandImage();
        _brand.SizeMode = PictureBoxSizeMode.Zoom;
        _brand.BackColor = Color.Transparent;
        _brand.Location = new Point(28, 20);
        _brand.Size = new Size(82, 82);
        header.Controls.Add(_brand);

        var kicker = new Label
        {
            AutoSize = true,
            BackColor = Color.Transparent,
            ForeColor = Color.FromArgb(185, 227, 231),
            Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
            Text = "AGENTE DE IMPRESIÓN",
            Location = new Point(128, 25),
        };
        var title = new Label
        {
            AutoSize = true,
            BackColor = Color.Transparent,
            ForeColor = Color.White,
            Font = new Font("Segoe UI", 19, FontStyle.Bold),
            Text = "Legasys Print Bridge",
            Location = new Point(124, 45),
        };
        var subtitle = new Label
        {
            AutoSize = true,
            BackColor = Color.Transparent,
            ForeColor = Color.FromArgb(225, 241, 243),
            Font = new Font("Segoe UI", 9.5f),
            Text = "Vincula esta computadora y selecciona su ticketera.",
            Location = new Point(128, 83),
        };
        header.Controls.Add(kicker);
        header.Controls.Add(title);
        header.Controls.Add(subtitle);
        return header;
    }

    private Control BuildBody(PrintAgentOptions options)
    {
        var body = new Panel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true,
            Padding = new Padding(28, 22, 28, 12),
            BackColor = Paper,
        };
        var card = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            ColumnCount = 2,
            RowCount = 6,
            Padding = new Padding(22, 18, 22, 18),
            BackColor = Color.White,
            Margin = Padding.Empty,
        };
        card.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 164));
        card.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (var row = 0; row < 6; row++) card.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        body.Controls.Add(card);

        var state = new Label
        {
            AutoSize = false,
            Dock = DockStyle.Fill,
            Height = 42,
            Padding = new Padding(12, 10, 12, 8),
            Margin = new Padding(0, 0, 0, 14),
            Text = _alreadyEnrolled
                ? "● Equipo vinculado · puedes cambiar la impresora sin generar otro código."
                : "● Primera configuración · necesitas un código temporal de Legasys.",
            ForeColor = _alreadyEnrolled ? Color.FromArgb(33, 110, 78) : Color.FromArgb(36, 95, 117),
            BackColor = _alreadyEnrolled ? Color.FromArgb(226, 244, 235) : Color.FromArgb(227, 243, 245),
        };
        card.Controls.Add(state, 0, 0);
        card.SetColumnSpan(state, 2);

        _baseUrl.Text = options.BaseUrl;
        _baseUrl.PlaceholderText = "https://legasys.tudominio.com";
        ConfigureInput(_baseUrl);
        var urlRow = BuildActionRow(_baseUrl, "Obtener código", (_, _) => OpenEnrollmentPage());
        AddField(card, 1, "Servidor Legasys", urlRow, "Debe usar HTTPS; localhost se admite únicamente para pruebas.");

        _enrollmentCode.Text = _alreadyEnrolled ? string.Empty : options.EnrollmentCode.Trim();
        _enrollmentCode.PlaceholderText = _alreadyEnrolled ? "Opcional: solo para volver a vincular" : "XXXX-XXXX-XXXX-XXXX";
        _enrollmentCode.CharacterCasing = CharacterCasing.Upper;
        ConfigureInput(_enrollmentCode);
        AddField(card, 2, "Código de vinculación", _enrollmentCode,
            _alreadyEnrolled ? "Déjalo vacío para conservar la vinculación actual." : "Se genera en Legasys, dura 20 minutos y se usa una sola vez.");

        ConfigureCombo(_printer);
        _printer.SelectedIndexChanged += (_, _) => LoadPaperSizes(options.PaperSizeName);
        var printerRow = BuildActionRow(_printer, "Actualizar", (_, _) => LoadPrinters(_printer.Text, _paperSize.Text));
        AddField(card, 3, "Impresora", printerRow, "Se muestran las impresoras instaladas para este usuario de Windows.");

        ConfigureCombo(_paperSize);
        AddField(card, 4, "Tamaño de papel", _paperSize, "Para la POS-80 usa Thermal Paper(80 x 297) cuando esté disponible.");

        _feedback.AutoSize = true;
        _feedback.Dock = DockStyle.Fill;
        _feedback.ForeColor = Muted;
        _feedback.Margin = new Padding(0, 12, 0, 0);
        _feedback.Text = $"Equipo: {Environment.MachineName} · Consulta de trabajos: cada {options.PollIntervalSeconds} segundos";
        card.Controls.Add(_feedback, 0, 5);
        card.SetColumnSpan(_feedback, 2);

        return body;
    }

    private Control BuildFooter()
    {
        var footer = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            Padding = new Padding(28, 16, 28, 14),
            BackColor = Color.White,
        };

        _saveButton.Text = _alreadyEnrolled ? "Guardar y reiniciar" : "Guardar y conectar";
        ConfigureButton(_saveButton, true, 164);
        _saveButton.Click += (_, _) => SaveAndClose();

        var cancel = new Button { Text = "Cancelar", DialogResult = DialogResult.Cancel };
        ConfigureButton(cancel, false, 104);

        var test = new Button { Text = "Imprimir prueba" };
        ConfigureButton(test, false, 142);
        test.Click += (_, _) => PrintTest();

        footer.Controls.Add(_saveButton);
        footer.Controls.Add(cancel);
        footer.Controls.Add(test);
        AcceptButton = _saveButton;
        CancelButton = cancel;
        return footer;
    }

    private static void ConfigureInput(TextBox input)
    {
        input.Dock = DockStyle.Fill;
        input.Font = new Font("Segoe UI", 10);
        input.BorderStyle = BorderStyle.FixedSingle;
        input.Margin = Padding.Empty;
    }

    private static void ConfigureCombo(ComboBox combo)
    {
        combo.Dock = DockStyle.Fill;
        combo.DropDownStyle = ComboBoxStyle.DropDownList;
        combo.Font = new Font("Segoe UI", 10);
        combo.IntegralHeight = false;
        combo.DropDownHeight = 220;
        combo.Margin = Padding.Empty;
    }

    private static void ConfigureButton(Button button, bool primary, int width)
    {
        button.Width = width;
        button.Height = 42;
        button.FlatStyle = FlatStyle.Flat;
        button.FlatAppearance.BorderSize = 1;
        button.FlatAppearance.BorderColor = primary ? Slate : Border;
        button.BackColor = primary ? Slate : Color.White;
        button.ForeColor = primary ? Color.White : Navy;
        button.Font = new Font("Segoe UI", 9.25f, FontStyle.Bold);
        button.Cursor = Cursors.Hand;
        button.Margin = new Padding(8, 0, 0, 0);
    }

    private static Control BuildActionRow(Control input, string buttonText, EventHandler handler)
    {
        var row = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            ColumnCount = 2,
            Margin = Padding.Empty,
        };
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 132));
        var button = new Button { Text = buttonText };
        ConfigureButton(button, false, 124);
        button.Dock = DockStyle.Fill;
        button.Height = 32;
        button.Click += handler;
        row.Controls.Add(input, 0, 0);
        row.Controls.Add(button, 1, 0);
        return row;
    }

    private static void AddField(TableLayoutPanel card, int row, string labelText, Control control, string hintText)
    {
        var label = new Label
        {
            AutoSize = true,
            Text = labelText,
            ForeColor = Navy,
            Font = new Font("Segoe UI", 9.25f, FontStyle.Bold),
            Margin = new Padding(0, 8, 12, 20),
        };
        var stack = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            ColumnCount = 1,
            RowCount = 2,
            Margin = new Padding(0, 0, 0, 14),
        };
        stack.Controls.Add(control, 0, 0);
        stack.Controls.Add(new Label
        {
            AutoSize = true,
            Dock = DockStyle.Fill,
            Text = hintText,
            ForeColor = Muted,
            Font = new Font("Segoe UI", 8.25f),
            Margin = new Padding(0, 5, 0, 0),
        }, 0, 1);
        card.Controls.Add(label, 0, row);
        card.Controls.Add(stack, 1, row);
    }

    private void LoadPrinters(string preferredPrinter, string preferredPaper)
    {
        _printer.BeginUpdate();
        _printer.Items.Clear();
        foreach (string printer in PrinterSettings.InstalledPrinters) _printer.Items.Add(printer);
        _printer.EndUpdate();

        var match = _printer.Items.Cast<string>()
            .FirstOrDefault(item => string.Equals(item, preferredPrinter, StringComparison.OrdinalIgnoreCase));
        if (match is not null) _printer.SelectedItem = match;
        else if (_printer.Items.Count > 0) _printer.SelectedIndex = 0;
        LoadPaperSizes(preferredPaper);
    }

    private void LoadPaperSizes(string preferredPaper)
    {
        var selectedPrinter = _printer.SelectedItem?.ToString() ?? string.Empty;
        _paperSize.BeginUpdate();
        _paperSize.Items.Clear();
        if (!string.IsNullOrWhiteSpace(selectedPrinter))
        {
            var settings = new PrinterSettings { PrinterName = selectedPrinter };
            if (settings.IsValid)
            {
                foreach (var name in settings.PaperSizes.Cast<PaperSize>()
                             .Select(item => item.PaperName)
                             .Where(name => !string.IsNullOrWhiteSpace(name))
                             .Distinct(StringComparer.OrdinalIgnoreCase))
                {
                    _paperSize.Items.Add(name);
                }
            }
        }
        _paperSize.EndUpdate();

        var match = _paperSize.Items.Cast<string>()
            .FirstOrDefault(item => string.Equals(item, preferredPaper, StringComparison.OrdinalIgnoreCase))
            ?? _paperSize.Items.Cast<string>().FirstOrDefault(item => item.Contains("80 x 297", StringComparison.OrdinalIgnoreCase));
        if (match is not null) _paperSize.SelectedItem = match;
        else if (_paperSize.Items.Count > 0) _paperSize.SelectedIndex = 0;
    }

    private void OpenEnrollmentPage()
    {
        if (!TryGetServerUri(out var server)) return;
        var enrollmentPage = new Uri(server, "mantenimiento/agentes-impresion/vincular");
        Process.Start(new ProcessStartInfo(enrollmentPage.AbsoluteUri) { UseShellExecute = true });
        SetFeedback("Legasys se abrió en el navegador. Genera el código y cópialo aquí.", false);
    }

    private void PrintTest()
    {
        var printer = _printer.SelectedItem?.ToString() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(printer))
        {
            SetFeedback("Selecciona una impresora antes de realizar la prueba.", true);
            return;
        }

        try
        {
            PrinterTestService.Print(printer, _paperSize.Text, 80, 297);
            SetFeedback("Prueba enviada correctamente a la impresora.", false);
        }
        catch (Exception ex)
        {
            SetFeedback($"No se pudo imprimir la prueba: {ex.Message}", true);
        }
    }

    private void SaveAndClose()
    {
        if (!TryGetServerUri(out var server)) return;
        var printer = _printer.SelectedItem?.ToString() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(printer))
        {
            SetFeedback("Selecciona la impresora que utilizará esta computadora.", true);
            return;
        }

        var code = _enrollmentCode.Text.Trim();
        var serverChanged = !string.Equals(
            _originalBaseUrl.TrimEnd('/'),
            server.AbsoluteUri.TrimEnd('/'),
            StringComparison.OrdinalIgnoreCase);
        if (!_alreadyEnrolled && string.IsNullOrWhiteSpace(code))
        {
            SetFeedback("Ingresa el código de vinculación generado en Legasys.", true);
            return;
        }
        if (_alreadyEnrolled && serverChanged && string.IsNullOrWhiteSpace(code))
        {
            SetFeedback("Al cambiar de servidor necesitas generar un código de vinculación nuevo.", true);
            return;
        }

        Result = new PrintAgentOptions
        {
            BaseUrl = server.AbsoluteUri.TrimEnd('/'),
            EnrollmentCode = code,
            PrinterName = printer,
            PollIntervalSeconds = Math.Max(2, Result.PollIntervalSeconds),
            HeartbeatIntervalSeconds = Math.Max(10, Result.HeartbeatIntervalSeconds),
            PaperWidthMillimeters = 80,
            PaperHeightMillimeters = 297,
            PaperSizeName = _paperSize.Text,
            RenderDpi = Result.RenderDpi <= 0 ? 203 : Result.RenderDpi,
        };
        ShouldResetCredential = !_alreadyEnrolled || serverChanged || !string.IsNullOrWhiteSpace(code);
        DialogResult = DialogResult.OK;
        Close();
    }

    private bool TryGetServerUri(out Uri server)
    {
        server = null!;
        var value = _baseUrl.Text.Trim();
        if (!Uri.TryCreate(value.TrimEnd('/') + "/", UriKind.Absolute, out var parsed)
            || (parsed.Scheme != Uri.UriSchemeHttps && !(parsed.Scheme == Uri.UriSchemeHttp && parsed.IsLoopback)))
        {
            SetFeedback("Usa una URL HTTPS válida. HTTP solo está permitido para localhost.", true);
            return false;
        }
        server = parsed;
        return true;
    }

    private void SetFeedback(string text, bool error)
    {
        _feedback.Text = text;
        _feedback.ForeColor = error ? Color.FromArgb(166, 61, 53) : Color.FromArgb(33, 110, 78);
    }

    private static Image LoadBrandImage()
    {
        using var stream = Assembly.GetExecutingAssembly()
            .GetManifestResourceStream("Legasys.PrintBridge.Assets.AppIcon.png");
        if (stream is null) return SystemIcons.Application.ToBitmap();
        using var temporary = new Bitmap(stream);
        return new Bitmap(temporary);
    }

    private sealed class GradientPanel : Panel
    {
        protected override void OnPaintBackground(PaintEventArgs e)
        {
            using var brush = new LinearGradientBrush(ClientRectangle, Navy, Slate, 135f);
            e.Graphics.FillRectangle(brush, ClientRectangle);
        }
    }
}
