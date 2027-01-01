using Microsoft.EntityFrameworkCore;
using Podcast.Data.Entities;

namespace Podcast.Data
{
    public class PodcastDbContext(DbContextOptions<PodcastDbContext> options) : DbContext(options)
    {
        public DbSet<Episode> Episodes => Set<Episode>();
        public DbSet<Segment> Segments => Set<Segment>();
        public DbSet<EpisodeSummary> EpisodeSummaries => Set<EpisodeSummary>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            _ = modelBuilder.Entity<EpisodeSummary>(static e =>
            {
                _ = e.HasOne<Episode>()
                    .WithOne()
                    .HasForeignKey<EpisodeSummary>(static x => x.EpisodeId)
                    .OnDelete(DeleteBehavior.Cascade);

                _ = e.Property(static x => x.SummaryStatus)
                    .HasConversion<string>()
                    .HasMaxLength(20);
            });

            _ = modelBuilder.Entity<Episode>(static e =>
            {
                _ = e.HasIndex(static x => x.SoundonGuid).IsUnique();
                _ = e.HasIndex(static x => x.PubDate);
                _ = e.HasIndex(static x => x.YoutubeId).IsUnique();

                _ = e.Property(static x => x.SubtitleStatus)
                    .HasConversion<string>()
                    .HasMaxLength(20);

                _ = e.Property(static x => x.TranscriptSource)
                    .HasConversion<string>()
                    .HasMaxLength(20);
            });

            _ = modelBuilder.Entity<Segment>(static s =>
            {
                _ = s.HasOne<Episode>()
                    .WithMany()
                    .HasForeignKey(static x => x.EpisodeId)
                    .OnDelete(DeleteBehavior.Cascade);
            });
        }
        protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
        {
            _ = configurationBuilder.Properties<DateTime>().HaveConversion<UtcDateTimeConverter>();
        }
    }
}