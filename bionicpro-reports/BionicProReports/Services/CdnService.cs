namespace BionicProReports.Services;

public class CdnService
{
    private readonly string _cdnBaseUrl;

    public CdnService(IConfiguration configuration)
    {
        _cdnBaseUrl = configuration["CDN_BASE_URL"] ?? "http://localhost:8082";
    }

    public string GetCdnUrl(string s3Key) => $"{_cdnBaseUrl}/cdn/reports/{s3Key}";
}
