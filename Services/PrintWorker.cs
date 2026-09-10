using Legasys.PrintBridge.Config;
using Legasys.PrintBridge.Models;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Legasys.PrintBridge.Services;

public sealed class PrintWorker : BackgroundService
{
    private readonly PrintAgentApiClient _api;
    private readonly CredentialStore _credentials;
    private readonly JobLedger _ledger;
    private readonly PdfPrintService _printer;
    private readonly PrintAgentOptions _options;
    private readonly UserSettingsStore _settings;
    private readonly AgentStatus _status;
    private readonly ILogger<PrintWorker> _logger;
    private DateTimeOffset _lastHeartbeat = DateTimeOffset.MinValue;
    private DateTimeOffset _lastCycleErrorLoggedAt = DateTimeOffset.MinValue;
    private string? _lastCycleErrorSignature;

    public PrintWorker(PrintAgentApiClient api, CredentialStore credentials, JobLedger ledger,
        PdfPrintService printer, IOptions<PrintAgentOptions> options, UserSettingsStore settings,
        AgentStatus status, ILogger<PrintWorker> logger)
    {
        _api = api;
        _credentials = credentials;
        _ledger = ledger;
        _printer = printer;
        _options = options.Value;
        _settings = settings;
        _status = status;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await EnsureEnrollmentAsync(stoppingToken);
                if (DateTimeOffset.UtcNow - _lastHeartbeat >= TimeSpan.FromSeconds(Math.Max(10, _options.HeartbeatIntervalSeconds)))
                {
                    await _api.HeartbeatAsync(stoppingToken);
                    _lastHeartbeat = DateTimeOffset.UtcNow;
                }

                var job = await _api.NextAsync(stoppingToken);
                _lastCycleErrorSignature = null;
                if (job is null)
                {
                    _status.Set($"Conectado · {_api.ResolvePrinterName()}");
                }
                else
                {
                    await ProcessAsync(job, stoppingToken);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { }
            catch (Exception ex)
            {
                _status.Set("Sin conexión · reintentando");
                LogCycleError(ex);
            }

            await Task.Delay(TimeSpan.FromSeconds(Math.Max(2, _options.PollIntervalSeconds)), stoppingToken);
        }
    }

    private async Task EnsureEnrollmentAsync(CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(_credentials.LoadToken())) return;
        if (string.IsNullOrWhiteSpace(_options.EnrollmentCode))
            throw new InvalidOperationException("Configure PrintAgent:EnrollmentCode antes del primer inicio.");

        _status.Set("Enlazando con Legasys…");
        _logger.LogInformation("Iniciando vinculación del equipo {MachineName}", Environment.MachineName);
        var enrollment = await _api.EnrollAsync(cancellationToken);
        _credentials.SaveToken(enrollment.Token);
        _settings.ClearEnrollmentCode(_options);
        _status.Set($"Enlazado · {enrollment.AgentName}");
        _logger.LogInformation(
            "Equipo vinculado. Agente {AgentName}; dispositivo {DeviceId}; notaría {CoComp}",
            enrollment.AgentName,
            enrollment.DeviceId,
            enrollment.CoComp);
    }

    private async Task ProcessAsync(PrintJob job, CancellationToken cancellationToken)
    {
        try
        {
            _status.Set($"Imprimiendo ticket {job.Ticket}…");
            _logger.LogInformation(
                "Trabajo recibido. Ticket {Ticket}; trabajo {JobId}; intento {AttemptId}; impresora {PrinterName}",
                job.Ticket,
                job.Id,
                job.AttemptId,
                _api.ResolvePrinterName());
            if (_ledger.WasPrinted(job.Id))
            {
                _logger.LogWarning(
                    "El trabajo {JobId} ya figura impreso localmente; se confirmará sin volver a imprimir",
                    job.Id);
                await _api.ReportAsync(job, true, null, cancellationToken);
                _logger.LogInformation("Confirmación recuperada para el trabajo {JobId}", job.Id);
                return;
            }

            var document = await _api.DownloadAsync(job, cancellationToken);
            _logger.LogInformation(
                "PDF descargado. Trabajo {JobId}; bytes {Bytes}; SHA-256 {Sha256}",
                job.Id,
                document.Bytes.Length,
                document.Sha256);
            _printer.Print(document.Bytes, _api.ResolvePrinterName());
            _logger.LogInformation("Trabajo {JobId} enviado al spooler de Windows", job.Id);
            _ledger.MarkPrinted(job.Id, document.Sha256);
            await _api.ReportAsync(job, true, null, cancellationToken);
            _logger.LogInformation("Trabajo {JobId} confirmado como impreso en Legasys", job.Id);
            _status.Set($"Ticket {job.Ticket} impreso");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Falló la impresión del trabajo {JobId}", job.Id);
            _status.Set($"Error al imprimir ticket {job.Ticket}");
            try { await _api.ReportAsync(job, false, ex.Message, cancellationToken); }
            catch (Exception reportError) { _logger.LogError(reportError, "No se pudo reportar el error del trabajo {JobId}", job.Id); }
        }
    }

    private void LogCycleError(Exception exception)
    {
        var now = DateTimeOffset.UtcNow;
        var signature = $"{exception.GetType().FullName}|{exception.Message}";
        if (string.Equals(signature, _lastCycleErrorSignature, StringComparison.Ordinal)
            && now - _lastCycleErrorLoggedAt < TimeSpan.FromMinutes(1))
        {
            return;
        }

        _lastCycleErrorSignature = signature;
        _lastCycleErrorLoggedAt = now;
        _logger.LogError(exception, "Error del ciclo de impresión; se reintentará automáticamente");
    }
}
