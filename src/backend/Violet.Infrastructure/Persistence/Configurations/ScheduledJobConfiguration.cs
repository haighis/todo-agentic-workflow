using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Violet.Domain.Scheduling;

namespace Violet.Infrastructure.Persistence.Configurations;

/// <summary>Maps the <see cref="ScheduledJob"/> aggregate.</summary>
internal sealed class ScheduledJobConfiguration : IEntityTypeConfiguration<ScheduledJob>
{
    public void Configure(EntityTypeBuilder<ScheduledJob> builder)
    {
        builder.ToTable("ScheduledJobs");
        builder.HasKey(j => j.Id);

        builder.Property(j => j.OwnerId).IsRequired();
        builder.Property(j => j.HangfireJobId).HasMaxLength(64);
        builder.Property(j => j.JobType).HasConversion<int>().IsRequired();
        builder.Property(j => j.Status).HasConversion<int>().IsRequired();
        builder.Property(j => j.ScheduledFor).IsRequired();
        builder.Property(j => j.RelatedEntityId);
        builder.Property(j => j.Channel).HasConversion<int>().IsRequired();
        builder.Property(j => j.TemplateId).HasMaxLength(128).IsRequired();
        builder.Property(j => j.TemplateDataJson).IsRequired();
        builder.Property(j => j.CreatedAt).IsRequired();
        builder.Property(j => j.UpdatedAt).IsRequired();

        builder.HasIndex(j => new { j.OwnerId, j.ScheduledFor });
        builder.HasIndex(j => new { j.Status, j.ScheduledFor });
    }
}
