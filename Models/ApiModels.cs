using System.Text.Json.Serialization;

namespace Legasys.PrintBridge.Models;

public sealed record EnrollmentRequest(
    [property: JsonPropertyName("enrollment_code")] string EnrollmentCode,
    [property: JsonPropertyName("machine_name")] string MachineName,
    [property: JsonPropertyName("mac_address")] string? MacAddress,
    [property: JsonPropertyName("local_ip_address")] string? LocalIpAddress,
    [property: JsonPropertyName("printer_name")] string PrinterName,
    [property: JsonPropertyName("version")] string Version);

public sealed record EnrollmentResponse(
    [property: JsonPropertyName("token")] string Token,
    [property: JsonPropertyName("device_id")] string DeviceId,
    [property: JsonPropertyName("agent_name")] string AgentName,
    [property: JsonPropertyName("co_comp")] int CoComp);

public sealed record HeartbeatRequest(
    [property: JsonPropertyName("machine_name")] string MachineName,
    [property: JsonPropertyName("mac_address")] string? MacAddress,
    [property: JsonPropertyName("local_ip_address")] string? LocalIpAddress,
    [property: JsonPropertyName("printer_name")] string PrinterName,
    [property: JsonPropertyName("version")] string Version);

public sealed record NextJobResponse([property: JsonPropertyName("job")] PrintJob? Job);

public sealed record PrintJob(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("attempt_id")] string AttemptId,
    [property: JsonPropertyName("type")] string Type,
    [property: JsonPropertyName("ticket")] int Ticket,
    [property: JsonPropertyName("document_url")] string DocumentUrl);

public sealed record JobResultRequest(
    [property: JsonPropertyName("attempt_id")] string AttemptId,
    [property: JsonPropertyName("status")] string Status,
    [property: JsonPropertyName("error")] string? Error);

public sealed record DownloadedDocument(byte[] Bytes, string Sha256);
