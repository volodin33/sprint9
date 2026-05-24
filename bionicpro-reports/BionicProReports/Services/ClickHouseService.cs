using ClickHouse.Client.ADO;
using ClickHouse.Client.Utility;
using BionicProReports.Models;

namespace BionicProReports.Services;

public class ClickHouseService
{
    private readonly string _connectionString;
    private readonly bool _useCdc;
    private readonly string _etlTable;
    private readonly string _cdcTable;
    private readonly ILogger<ClickHouseService> _logger;

    public ClickHouseService(IConfiguration configuration, ILogger<ClickHouseService> logger)
    {
        _logger = logger;
        var host = configuration["CLICKHOUSE_HOST"] ?? "clickhouse";
        var port = configuration["CLICKHOUSE_PORT"] ?? "8123";
        var db = configuration["CLICKHOUSE_DB"] ?? "reports";
        _connectionString = $"Host={host};Port={port};Database={db}";

        var envUseCdc = configuration["USE_CDC"];
        if (!string.IsNullOrEmpty(envUseCdc))
            _useCdc = envUseCdc.Equals("true", StringComparison.OrdinalIgnoreCase);
        else
            _useCdc = configuration.GetValue<bool>("ClickHouse:UseCDC");

        _etlTable = configuration["ClickHouse:EtlTable"] ?? "reports.user_prosthesis_report";
        _cdcTable = configuration["ClickHouse:CdcTable"] ?? "reports.user_prosthesis_report_cdc";

        _logger.LogInformation("ClickHouseService: UseCDC={UseCDC}, table={Table}",
            _useCdc, _useCdc ? _cdcTable : _etlTable);
    }

    public bool UseCdc => _useCdc;

    public async Task<DateTime?> GetLastEtlTimestampAsync()
    {
        if (_useCdc)
            return DateTime.UtcNow;

        using var conn = new ClickHouseConnection(_connectionString);
        await conn.OpenAsync();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
            SELECT max(finished_at)
            FROM reports.etl_runs
            WHERE status = 'success'";

        var result = await cmd.ExecuteScalarAsync();
        if (result == null || result == DBNull.Value)
            return null;

        if (result is DateTime dt)
            return dt;

        return null;
    }

    public async Task<DateOnly?> GetLastAvailableDateAsync()
    {
        if (_useCdc)
            return DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-1));

        using var conn = new ClickHouseConnection(_connectionString);
        await conn.OpenAsync();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
            SELECT max(processed_date)
            FROM reports.etl_runs
            WHERE status = 'success'";

        var result = await cmd.ExecuteScalarAsync();
        if (result == null || result == DBNull.Value)
            return null;

        if (result is DateTime dt)
            return DateOnly.FromDateTime(dt);

        return null;
    }

    public Task<List<ReportRow>> GetReportAsync(string userId, DateOnly from, DateOnly to)
    {
        return _useCdc
            ? GetReportCdcAsync(userId, from, to)
            : GetReportEtlAsync(userId, from, to);
    }

    private async Task<List<ReportRow>> GetReportEtlAsync(string userId, DateOnly from, DateOnly to)
    {
        _logger.LogInformation(
            "SELECT FROM {Table} WHERE user_id = '{UserId}' AND report_date BETWEEN '{From}' AND '{To}'",
            _etlTable, userId, from, to);

        using var conn = new ClickHouseConnection(_connectionString);
        await conn.OpenAsync();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = @$"
            SELECT
                user_id,
                report_date,
                prosthesis_id,
                prosthesis_model,
                purchase_date,
                avg_response_ms,
                total_movements,
                battery_cycles,
                error_count
            FROM {_etlTable}
            WHERE user_id = '{userId.Replace("'", "''")}'
              AND report_date >= toDate('{from:yyyy-MM-dd}')
              AND report_date <= toDate('{to:yyyy-MM-dd}')
            ORDER BY report_date";

        return await ReadReportRows(cmd);
    }

    private async Task<List<ReportRow>> GetReportCdcAsync(string userId, DateOnly from, DateOnly to)
    {
        _logger.LogInformation(
            "SELECT FROM {Table} FINAL WHERE user_id = '{UserId}' AND report_date BETWEEN '{From}' AND '{To}'",
            _cdcTable, userId, from, to);

        using var conn = new ClickHouseConnection(_connectionString);
        await conn.OpenAsync();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = @$"
            SELECT
                user_id,
                report_date,
                prosthesis_id,
                prosthesis_model,
                purchase_date,
                avg_response_ms,
                total_movements,
                battery_cycles,
                error_count
            FROM {_cdcTable} FINAL
            WHERE user_id = '{userId.Replace("'", "''")}'
              AND report_date >= toDate('{from:yyyy-MM-dd}')
              AND report_date <= toDate('{to:yyyy-MM-dd}')
            ORDER BY report_date";

        return await ReadReportRows(cmd);
    }

    private static async Task<List<ReportRow>> ReadReportRows(ClickHouseCommand cmd)
    {
        var rows = new List<ReportRow>();
        using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            rows.Add(new ReportRow
            {
                UserId = reader.GetString(0),
                ReportDate = DateOnly.FromDateTime(reader.GetDateTime(1)),
                ProsthesisId = reader.GetString(2),
                ProsthesisModel = reader.GetString(3),
                PurchaseDate = DateOnly.FromDateTime(reader.GetDateTime(4)),
                AvgResponseMs = Convert.ToDouble(reader.GetValue(5)),
                TotalMovements = Convert.ToUInt64(reader.GetValue(6)),
                BatteryCycles = Convert.ToUInt32(reader.GetValue(7)),
                ErrorCount = Convert.ToUInt32(reader.GetValue(8)),
            });
        }
        return rows;
    }
}
