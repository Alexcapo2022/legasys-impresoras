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
                _logger.LogError(ex, "Error del ciclo de impresión");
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
        var enrollment = await _api.EnrollAsync(cancellationToken);
        _credentials.SaveToken(enrollment.Token);
        _settings.ClearEnrollmentCode(_options);
        _status.Set($"Enlazado · {enrollment.AgentName}");
    }

    private async Task ProcessAsync(PrintJob job, CancellationToken cancellationToken)
    {
        try
        {
            _status.Set($"Imprimiendo ticket {job.Ticket}…");
            if (_ledger.WasPrinted(job.Id))
            {
                await _api.ReportAsync(job, true, null, cancellationToken);
                return;
            }

            var document = await _api.DownloadAsync(job, cancellationToken);
            _printer.Print(document.Bytes, _api.ResolvePrinterName());
            _ledger.MarkPrinted(job.Id, document.Sha256);
            await _api.ReportAsync(job, true, null, cancellationToken);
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
}
