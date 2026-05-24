using Amazon;
using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;

namespace BionicProReports.Services;

public interface IS3Service
{
    Task<bool> ExistsAsync(string key);
    Task UploadAsync(string key, string jsonContent);
}

public class S3Service : IS3Service, IDisposable
{
    private readonly AmazonS3Client _client;
    private readonly string _bucket;
    private readonly ILogger<S3Service> _logger;

    public S3Service(IConfiguration configuration, ILogger<S3Service> logger)
    {
        _logger = logger;
        _bucket = configuration["S3_BUCKET"] ?? "reports";

        var endpoint = configuration["S3_ENDPOINT"] ?? "http://minio:9000";
        var accessKey = configuration["S3_ACCESS_KEY"] ?? "minioadmin";
        var secretKey = configuration["S3_SECRET_KEY"] ?? "minioadmin";

        var config = new AmazonS3Config
        {
            ServiceURL = endpoint,
            ForcePathStyle = true,
            AuthenticationRegion = "us-east-1",
        };
        _client = new AmazonS3Client(new BasicAWSCredentials(accessKey, secretKey), config);
    }

    public async Task<bool> ExistsAsync(string key)
    {
        try
        {
            await _client.GetObjectMetadataAsync(_bucket, key);
            _logger.LogInformation("S3 cache HIT: {Key}", key);
            return true;
        }
        catch (AmazonS3Exception ex) when (ex.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            _logger.LogInformation("S3 cache MISS: {Key}", key);
            return false;
        }
    }

    public async Task UploadAsync(string key, string jsonContent)
    {
        var request = new PutObjectRequest
        {
            BucketName = _bucket,
            Key = key,
            ContentBody = jsonContent,
            ContentType = "application/json",
        };
        await _client.PutObjectAsync(request);
        _logger.LogInformation("S3 upload OK: {Key}", key);
    }

    public void Dispose() => _client.Dispose();
}
