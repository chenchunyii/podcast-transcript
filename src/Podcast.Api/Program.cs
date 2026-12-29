using Microsoft.EntityFrameworkCore;
using Podcast.Data;
using Podcast.Services;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();

const string connectionName = "Podcast";
string connStr = builder.Configuration.GetConnectionString(connectionName)
    ?? throw new InvalidOperationException(
       $"找不到連線字串 {connectionName}。開發時請設定 User Secrets（環境需為 Development），部署時請設定環境變數 ConnectionStrings__{connectionName}。");
builder.Services.AddPodcastData(connStr);

builder.Services.AddScoped<EpisodeService>();

builder.Services.AddControllers();

// 500 與沒有內容的 4xx（例如路由不存在）也統一回 ProblemDetails
builder.Services.AddProblemDetails();

builder.Services.AddHealthChecks();


var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.MapHealthChecks("/api/health");
app.MapControllers();

app.Run();

