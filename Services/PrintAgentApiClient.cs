using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography;
using Legasys.PrintBridge.Config;
using Legasys.PrintBridge.Models;
using Microsoft.Extensions.Options;

namespace Legasys.PrintBridge.Services;

public sealed class PrintAgentApiClient
{
    private readonly HttpClient _http;
    private readonly PrintAgentOptions _options;
    private readonly CredentialStore _credentials;

    public PrintAgentApiClient(HttpClient http, IOptions<PrintAgentOptions> options, CredentialStore credentials)
    {
        _http = http;
        _options = options.Value;
        _credentials = credentials;
        var baseAddress = new Uri(_options.BaseUrl.TrimEnd('/') + "/");
        if (baseAddress.Scheme != Uri.UriSchemeHttps && !baseAddress.IsLoopback)
            throw new InvalidOperationException("La URL del servidor debe usar HTTPS (HTTP solo se admite en localhost).");
        _http.BaseAddress = baseAddress;
        _http.Timeout = TimeSpan.FromSeconds(30);
        _http.DefaultRequestHeaders.UserAgent.ParseAdd($"LegasysPrintBridge/{Version}");
    }

    public static string Version => typeof(PrintAgentApiClient).Assembly.GetName().Version?.ToString(3) ?? "1.0.0";

    public async Task<EnrollmentResponse> EnrollAsync(CancellationToken cancellationToken)
    {
        var response = await _http.PostAsJsonAsync("api/v1/print-agent/enroll", new EnrollmentRequest(
            _options.EnrollmentCode,
            Environment.MachineName,
            ResolveMacAddress(),
            ResolveLocalIpAddress(),
            ResolvePrinterName(),
            Version), cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
        return (await response.Content.ReadFromJsonAsync<EnrollmentResponse>(cancellationToken: cancellationToken))!;
    }

    public async Task HeartbeatAsync(CancellationToken cancellationToken)
    {
        using var request = Authorized(HttpMethod.Post, "api/v1/print-agent/heartbeat");
        request.Content = JsonContent.Create(new HeartbeatRequest(
            Environment.MachineName,
            ResolveMacAddress(),
            ResolveLocalIpAddress(),
            ResolvePrinterName(),
            Version));
        using var response = await _http.SendAsync(request, cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
    }

    public async Task<PrintJob?> NextAsync(CancellationToken cancellationToken)
    {
        using var request = Authorized(HttpMethod.Post, "api/v1/print-agent/jobs/next");
        request.Content = JsonContent.Create(new { });
        using var response = await _http.SendAsync(request, cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
        var payload = await response.Content.ReadFromJsonAsync<NextJobResponse>(cancellationToken: cancellationToken);
        return payload?.Job;
    }

    public async Task<DownloadedDocument> DownloadAsync(PrintJob job, CancellationToken cancellationToken)
    {
        using var request = Authorized(HttpMethod.Get, job.DocumentUrl);
        request.Headers.Add("X-Legasys-Attempt", job.AttemptId);
        using var response = await _http.SendAsync(request, cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
        var bytes = await response.Content.ReadAsByteArrayAsync(cancellationToken);
        var calculated = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
        var expected = response.Headers.TryGetValues("X-Content-SHA256", out var values) ? values.FirstOrDefault() : null;
        if (!string.IsNullOrWhiteSpace(expected) && !CryptographicOperations.FixedTimeEquals(
                Convert.FromHexString(expected), Convert.FromHexString(calculated)))
        {
            throw new InvalidDataException("El hash del PDF recibido no coincide.");
        }
        return new DownloadedDocument(bytes, calculated);
    }

    public async Task ReportAsync(PrintJob job, bool printed, string? error, CancellationToken cancellationToken)
    {
        using var request = Authorized(HttpMethod.Post, $"api/v1/print-agent/jobs/{job.Id}/result");
        request.Content = JsonContent.Create(new JobResultRequest(job.AttemptId, printed ? "printed" : "error", error));
        using var response = await _http.SendAsync(request, cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
    }

    public string ResolvePrinterName() => string.IsNullOrWhiteSpace(_options.PrinterName)
        ? new System.Drawing.Printing.PrinterSettings().PrinterName
        : _options.PrinterName;

    public static string? ResolveMacAddress()
    {
        try
        {
            var adapter = NetworkInterface.GetAllNetworkInterfaces()
                .Where(item => item.OperationalStatus == OperationalStatus.Up
                    && item.NetworkInterfaceType is not NetworkInterfaceType.Loopback
                    && item.NetworkInterfaceType is not NetworkInterfaceType.Tunnel
                    && item.GetPhysicalAddress().GetAddressBytes().Length == 6)
                .OrderBy(item => item.NetworkInterfaceType == NetworkInterfaceType.Ethernet ? 0 : 1)
                .ThenBy(item => item.Name, StringComparer.OrdinalIgnoreCase)
                .FirstOrDefault();
            var bytes = adapter?.GetPhysicalAddress().GetAddressBytes();

            return bytes is { Length: 6 }
                ? string.Join(":", bytes.Select(value => value.ToString("X2")))
                : null;
        }
        catch (NetworkInformationException)
        {
            return null;
        }
    }

    public static string? ResolveLocalIpAddress()
    {
        try
        {
            return NetworkInterface.GetAllNetworkInterfaces()
                .Where(item => item.OperationalStatus == OperationalStatus.Up
                    && item.NetworkInterfaceType is not NetworkInterfaceType.Loopback
                    && item.NetworkInterfaceType is not NetworkInterfaceType.Tunnel)
                .OrderBy(item => item.GetIPProperties().GatewayAddresses.Any(gateway =>
                    gateway.Address.AddressFamily == AddressFamily.InterNetwork
                    && !gateway.Address.Equals(System.Net.IPAddress.Any)) ? 0 : 1)
                .ThenBy(item => item.NetworkInterfaceType == NetworkInterfaceType.Ethernet ? 0 : 1)
                .ThenBy(item => item.Name, StringComparer.OrdinalIgnoreCase)
                .SelectMany(item => item.GetIPProperties().UnicastAddresses)
                .Select(item => item.Address)
                .Where(address => address.AddressFamily == AddressFamily.InterNetwork
                    && !System.Net.IPAddress.IsLoopback(address)
                    && !address.ToString().StartsWith("169.254.", StringComparison.Ordinal))
                .Select(address => address.ToString())
                .FirstOrDefault();
        }
        catch (NetworkInformationException)
        {
            return null;
        }
    }

    private HttpRequestMessage Authorized(HttpMethod method, string uri)
    {
        var token = _credentials.LoadToken() ?? throw new InvalidOperationException("El agente no está enrolado.");
        var request = new HttpRequestMessage(method, uri);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return request;
    }

    private static async Task EnsureSuccessAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        if (response.IsSuccessStatusCode) return;
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        throw new HttpRequestException($"Legasys respondió {(int)response.StatusCode}: {body}", null, response.StatusCode);
    }
}
