using System.Net;
using Podcast.Data;
using Podcast.Services;
using Podcast.Worker.Jobs;
using Podcast.Worker.Notifications;
using Podcast.Worker.Subtitles;
using Podcast.Worker.YtDlp;

HostApplicationBuilder builder = Host.CreateApplicationBuilder(args);

const string connectionName = "Podcast";
string connStr = builder.Configuration.GetConnectionString(connectionName)
    ?? throw new InvalidOperationException(
       $"找不到連線字串 {connectionName}。開發時請設定 User Secrets（環境需為 Development），部署時請設定環境變數 ConnectionStrings__{connectionName}。");

builder.Services.AddPodcastData(connStr);

builder.Services.AddHttpClient<GeminiService>(static client =>
{
    client.BaseAddress = new Uri("https://generativelanguage.googleapis.com/v1beta/");
    client.Timeout = TimeSpan.FromMinutes(1);
});

builder.Services.AddHttpClient(RssSyncJob.HttpClientName, static client =>
{
    client.Timeout = TimeSpan.FromSeconds(60);
    client.DefaultRequestHeaders.UserAgent.ParseAdd("podcast-transcript-worker/1.0");
})
.ConfigurePrimaryHttpMessageHandler(static () => new SocketsHttpHandler
{
    AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate
});

builder.Services.AddHttpClient(TelegramNotifier.HttpClientName, static client =>
{
    client.Timeout = TimeSpan.FromSeconds(10);
})
.RemoveAllLoggers();

builder.Services.AddSingleton<TelegramNotifier>();
builder.Services.AddSingleton<YtDlpClient>();
builder.Services.AddSingleton<TranscriptWriter>();

builder.Services.AddHostedService<YouTubeSyncJob>();
builder.Services.AddHostedService<RssSyncJob>();
builder.Services.AddHostedService<SubtitleFetchJob>();
builder.Services.AddHostedService<SummaryJob>();

builder.Services.AddScoped<SummaryService>();

IHost host = builder.Build();
host.Run();
