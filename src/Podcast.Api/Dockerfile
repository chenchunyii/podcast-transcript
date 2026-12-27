# syntax=docker/dockerfile:1
# Build context 是 repo 根目錄（Api 參考了 Data 與 Services，只用 src/Podcast.Api 當 context 會找不到）：
#   docker build -f src/Podcast.Api/Dockerfile -t podcast-api .
# 執行時必須提供環境變數 ConnectionStrings__Podcast

# ---- 階段 1：還原與發佈 ----
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /repo

# 先只複製 .csproj 再 restore：程式碼改了但套件沒變時，這一層會用快取
COPY src/Podcast.Data/Podcast.Data.csproj src/Podcast.Data/
COPY src/Podcast.Services/Podcast.Services.csproj src/Podcast.Services/
COPY src/Podcast.Api/Podcast.Api.csproj src/Podcast.Api/
RUN dotnet restore src/Podcast.Api/Podcast.Api.csproj

COPY src/Podcast.Data/ src/Podcast.Data/
COPY src/Podcast.Services/ src/Podcast.Services/
COPY src/Podcast.Api/ src/Podcast.Api/

# UseAppHost=false：用 dotnet Podcast.Api.dll 啟動，不需要另外產生原生執行檔
RUN dotnet publish src/Podcast.Api/Podcast.Api.csproj \
        -c Release --no-restore -o /out /p:UseAppHost=false

# ---- 階段 2：只含 ASP.NET Core runtime 與發佈結果，不含 SDK 與原始碼 ----
FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /out ./
# 官方 image 內建的非 root 使用者；非 root 不能綁 1024 以下的 port，所以官方預設用 8080
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "Podcast.Api.dll"]
