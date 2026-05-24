using BionicProReports.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Configuration.AddEnvironmentVariables();

builder.Services.AddControllers()
    .AddJsonOptions(opts =>
    {
        opts.JsonSerializerOptions.PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.SnakeCaseLower;
        opts.JsonSerializerOptions.DictionaryKeyPolicy = System.Text.Json.JsonNamingPolicy.SnakeCaseLower;
        opts.JsonSerializerOptions.PropertyNameCaseInsensitive = true;
    });

builder.Services.AddSingleton<ClickHouseService>();
builder.Services.AddHttpClient<AuthService>();
builder.Services.AddSingleton<IS3Service, S3Service>();
builder.Services.AddSingleton<CdnService>();
builder.Services.AddSingleton<YandexProfileService>();

var app = builder.Build();

app.MapControllers();
app.Run();
