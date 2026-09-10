using System.Text.Json;

namespace Legasys.PrintBridge.Config;

public sealed class UserSettingsStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
    };

    private readonly object _sync = new();
    private readonly string _path;

    public UserSettingsStore()
    {
        var directory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Legasys", "PrintBridge");
        Directory.CreateDirectory(directory);
        _path = Path.Combine(directory, "settings.json");
    }

    public bool Exists => File.Exists(_path);

    public PrintAgentOptions Load(PrintAgentOptions defaults)
    {
        lock (_sync)
        {
            if (!File.Exists(_path)) return defaults.Copy();

            try
            {
                return JsonSerializer.Deserialize<PrintAgentOptions>(File.ReadAllText(_path), JsonOptions)
                    ?? defaults.Copy();
            }
            catch (JsonException)
            {
                return defaults.Copy();
            }
        }
    }

    public void Save(PrintAgentOptions options)
    {
        lock (_sync)
        {
            var temporaryPath = _path + ".tmp";
            File.WriteAllText(temporaryPath, JsonSerializer.Serialize(options, JsonOptions));
            File.Move(temporaryPath, _path, true);
        }
    }

    public void ClearEnrollmentCode(PrintAgentOptions current)
    {
        lock (_sync)
        {
            var saved = File.Exists(_path)
                ? JsonSerializer.Deserialize<PrintAgentOptions>(File.ReadAllText(_path), JsonOptions) ?? current.Copy()
                : current.Copy();
            if (string.IsNullOrWhiteSpace(saved.EnrollmentCode)) return;
            saved.EnrollmentCode = string.Empty;
            File.WriteAllText(_path, JsonSerializer.Serialize(saved, JsonOptions));
        }
    }
}
