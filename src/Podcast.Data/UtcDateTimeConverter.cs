using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Podcast.Data;

public sealed class UtcDateTimeConverter() : ValueConverter<DateTime, DateTime>(
    v => v,                                          // 寫入：原樣存
    v => DateTime.SpecifyKind(v, DateTimeKind.Utc)); // 讀出：標記為 UTC