using BionicProReports.Models;
using Npgsql;

namespace BionicProReports.Services;

public class YandexProfileService
{
    private readonly string _connStr;
    private readonly ILogger<YandexProfileService> _logger;

    public YandexProfileService(IConfiguration config, ILogger<YandexProfileService> logger)
    {
        _connStr = config["POSTGRES_CONNECTION"] ?? "Host=postgres;Port=5432;Database=bionicpro;Username=bionicpro;Password=bionicpro_password";
        _logger = logger;
        EnsureTable();
    }

    private void EnsureTable()
    {
        using var conn = new NpgsqlConnection(_connStr);
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            CREATE TABLE IF NOT EXISTS yandex_profiles (
                yandex_id  TEXT PRIMARY KEY,
                email      TEXT NOT NULL,
                real_name  TEXT NOT NULL DEFAULT '',
                login      TEXT NOT NULL DEFAULT '',
                created_at TIMESTAMPTZ NOT NULL DEFAULT NOW(),
                updated_at TIMESTAMPTZ NOT NULL DEFAULT NOW()
            )
            """;
        cmd.ExecuteNonQuery();
    }

    public async Task UpsertAsync(YandexProfileRequest req)
    {
        await using var conn = new NpgsqlConnection(_connStr);
        await conn.OpenAsync();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO yandex_profiles (yandex_id, email, real_name, login, created_at, updated_at)
            VALUES (@id, @email, @real_name, @login, NOW(), NOW())
            ON CONFLICT (yandex_id) DO UPDATE SET
                email      = EXCLUDED.email,
                real_name  = EXCLUDED.real_name,
                login      = EXCLUDED.login,
                updated_at = NOW()
            """;
        cmd.Parameters.AddWithValue("id", req.YandexId);
        cmd.Parameters.AddWithValue("email", req.Email);
        cmd.Parameters.AddWithValue("real_name", req.RealName);
        cmd.Parameters.AddWithValue("login", req.Login);
        await cmd.ExecuteNonQueryAsync();
        _logger.LogInformation("Upserted Yandex profile for yandex_id={Id}", req.YandexId);
    }

    public async Task<YandexProfile?> GetAsync(string yandexId)
    {
        await using var conn = new NpgsqlConnection(_connStr);
        await conn.OpenAsync();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT yandex_id, email, real_name, login, created_at, updated_at FROM yandex_profiles WHERE yandex_id = @id";
        cmd.Parameters.AddWithValue("id", yandexId);
        await using var reader = await cmd.ExecuteReaderAsync();
        if (!await reader.ReadAsync()) return null;
        return new YandexProfile
        {
            YandexId = reader.GetString(0),
            Email = reader.GetString(1),
            RealName = reader.GetString(2),
            Login = reader.GetString(3),
            CreatedAt = reader.GetDateTime(4),
            UpdatedAt = reader.GetDateTime(5),
        };
    }
}
