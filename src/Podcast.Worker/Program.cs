using System.Net;
using Podcast.Data;
using Podcast.Services;
using Podcast.Worker.Jobs;
using Podcast.Worker.Jobs.Backfill;
using Podcast.Worker.Notifications;
using Podcast.Worker.Subtitles;
using Podcast.Worker.YtDlp;

// 第一個參數不是選項（-- 開頭）就當成指令。打錯字要直接報錯，不能默默啟動常駐 Job
string? command = args.FirstOrDefault(static a => !string.IsNullOrWhiteSpace(a));
bool isBackfill = command == "backfill";
if (!isBackfill && command is not null && !command.StartsWith('-'))
{
    Console.Error.WriteLine($"不認得的指令：{command}。可用的指令：backfill --year <年份> [--limit <集數>]");
    return 1;
}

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

if (isBackfill)
{
    builder.Services.AddSingleton<BackfillRunner>();
}
else
{
    builder.Services.AddHostedService<YouTubeSyncJob>();
    builder.Services.AddHostedService<RssSyncJob>();
    builder.Services.AddHostedService<SubtitleFetchJob>();
    builder.Services.AddHostedService<SummaryJob>();
}

builder.Services.AddScoped<SummaryService>();

using IHost host = builder.Build();

if (!isBackfill)
{
    host.Run();
    return 0;
}

// CreateApplicationBuilder(args) 已經把 --year、--limit 讀進 Configuration
int? year = builder.Configuration.GetValue<int?>("year");
int? limit = builder.Configuration.GetValue<int?>("limit");
if (year is null || limit <= 0)
{
    Console.Error.WriteLine("用法：backfill --year <年份> [--limit <集數，至少 1>]");
    return 1;
}

// 要 StartAsync 才會接手 Ctrl+C / SIGTERM，並透過 ApplicationStopping 通知取消
await host.StartAsync();
CancellationToken stopping = host.Services.GetRequiredService<IHostApplicationLifetime>().ApplicationStopping;
try
{
    bool succeeded = await host.Services.GetRequiredService<BackfillRunner>().RunAsync(year.Value, limit, stopping);
    return succeeded ? 0 : 1;
}
catch (OperationCanceledException) when (stopping.IsCancellationRequested)
{
    return 1;
}
finally
{
    await host.StopAsync();
}
