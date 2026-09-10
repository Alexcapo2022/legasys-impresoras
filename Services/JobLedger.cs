using Microsoft.Data.Sqlite;

namespace Legasys.PrintBridge.Services;

public sealed class JobLedger
{
    private readonly string _connectionString;

    public JobLedger()
    {
        var directory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Legasys", "PrintBridge");
        Directory.CreateDirectory(directory);
        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = Path.Combine(directory, "jobs.db"),
            Mode = SqliteOpenMode.ReadWriteCreate,
        }.ToString();
        Initialize();
    }

    public bool WasPrinted(string jobId)
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT 1 FROM printed_jobs WHERE job_id = $id LIMIT 1";
        command.Parameters.AddWithValue("$id", jobId);
        return command.ExecuteScalar() is not null;
    }

    public void MarkPrinted(string jobId, string sha256)
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "INSERT OR IGNORE INTO printed_jobs(job_id, sha256, printed_at) VALUES($id, $sha, $at)";
        command.Parameters.AddWithValue("$id", jobId);
        command.Parameters.AddWithValue("$sha", sha256);
        command.Parameters.AddWithValue("$at", DateTimeOffset.UtcNow.ToString("O"));
        command.ExecuteNonQuery();
    }

    private void Initialize()
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            CREATE TABLE IF NOT EXISTS printed_jobs (
                job_id TEXT PRIMARY KEY,
                sha256 TEXT NOT NULL,
                printed_at TEXT NOT NULL
            );
            """;
        command.ExecuteNonQuery();
    }
}
