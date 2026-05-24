namespace BionicProReports.Models;

public class ReportRow
{
    public string UserId { get; set; } = string.Empty;
    public DateOnly ReportDate { get; set; }
    public string ProsthesisId { get; set; } = string.Empty;
    public string ProsthesisModel { get; set; } = string.Empty;
    public DateOnly PurchaseDate { get; set; }
    public double AvgResponseMs { get; set; }
    public ulong TotalMovements { get; set; }
    public uint BatteryCycles { get; set; }
    public uint ErrorCount { get; set; }
}

public class ReportSummary
{
    public double AvgResponseMs { get; set; }
    public ulong TotalMovements { get; set; }
    public uint BatteryCycles { get; set; }
    public uint ErrorCount { get; set; }
}

public class ReportResponse
{
    public string UserId { get; set; } = string.Empty;
    public ReportPeriod Period { get; set; } = new();
    public string? ProsthesisId { get; set; }
    public string? ProsthesisModel { get; set; }
    public ReportSummary Summary { get; set; } = new();
    public List<ReportRow> Daily { get; set; } = new();
}

public class ReportPeriod
{
    public string From { get; set; } = string.Empty;
    public string To { get; set; } = string.Empty;
}

public class NotReadyResponse
{
    public string Status { get; set; } = "not_ready";
    public string Message { get; set; } = string.Empty;
    public string? LastAvailableDate { get; set; }
}
