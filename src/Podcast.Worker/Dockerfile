# syntax=docker/dockerfile:1
# Build context 是 repo 根目錄：
#   docker build -f src/Podcast.Worker/Dockerfile -t podcast-worker .
# 執行時必須提供環境變數 ConnectionStrings__Podcast

# ---- 階段 1：還原與發佈 ----
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /repo

# 先只複製 .csproj 再 restore：程式碼改了但套件沒變時，這一層會用快取
COPY src/Podcast.Data/Podcast.Data.csproj src/Podcast.Data/
COPY src/Podcast.Worker/Podcast.Worker.csproj src/Podcast.Worker/
COPY src/Podcast.Services/Podcast.Services.csproj src/Podcast.Services/
RUN dotnet restore src/Podcast.Worker/Podcast.Worker.csproj

COPY src/Podcast.Data/ src/Podcast.Data/
COPY src/Podcast.Worker/ src/Podcast.Worker/
COPY src/Podcast.Services/ src/Podcast.Services/

# UseAppHost=false：用 dotnet Podcast.Worker.dll 啟動，不需要另外產生原生執行檔
RUN dotnet publish src/Podcast.Worker/Podcast.Worker.csproj \
        -c Release --no-restore -o /out /p:UseAppHost=false

# ---- 階段 2：下載最新版 yt-dlp 並核對 checksum ----
FROM mcr.microsoft.com/dotnet/runtime:10.0 AS ytdlp
WORKDIR /download
# 用 ADD 而不是 RUN curl：每次 build 都會檢查遠端檔案，有新版就重抓；
# RUN curl 只要指令文字沒變就會一直用快取，yt-dlp 會停在舊版。
ADD https://github.com/yt-dlp/yt-dlp/releases/latest/download/yt-dlp_linux ./
ADD https://github.com/yt-dlp/yt-dlp/releases/latest/download/SHA2-256SUMS ./
RUN grep ' yt-dlp_linux$' SHA2-256SUMS | sha256sum -c - \
    && chmod 755 yt-dlp_linux

# ---- 階段 3：.NET runtime + yt-dlp + Deno ----
# Worker 不提供 HTTP 服務，用 runtime 就夠，不需要 aspnet
FROM mcr.microsoft.com/dotnet/runtime:10.0
# yt-dlp 用 Deno 解 YouTube 的 JS challenge，放在 PATH 裡就會自動使用
COPY --from=denoland/deno:bin-2.9.10 /deno /usr/local/bin/deno
COPY --from=ytdlp /download/yt-dlp_linux /usr/local/bin/yt-dlp
WORKDIR /app
COPY --from=build /out ./
# 官方 image 內建的非 root 使用者
USER $APP_UID
# 用執行時的身分確認兩個工具都能啟動，有問題就讓 build 失敗，不要等到部署後才發現
RUN yt-dlp --version && deno --version
ENTRYPOINT ["dotnet", "Podcast.Worker.dll"]
