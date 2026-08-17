using AiTaskNotifier.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AiTaskNotifier.Infrastructure.Persistence.Configurations;

/// <summary>
/// <see cref="NotificationRecord"/> eşlemesi.
/// </summary>
public sealed class NotificationRecordConfiguration : IEntityTypeConfiguration<NotificationRecord>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<NotificationRecord> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("Notifications");
        builder.HasKey(record => record.Id);

        builder.Property(record => record.Title).IsRequired().HasMaxLength(300);
        builder.Property(record => record.Body).IsRequired().HasMaxLength(4000);
        builder.Property(record => record.Tags).HasMaxLength(500);
        builder.Property(record => record.ClickUrl).HasMaxLength(1000);
        builder.Property(record => record.ContextJson).HasMaxLength(2000);
        builder.Property(record => record.LastError).HasMaxLength(2000);
        builder.Property(record => record.ProviderMessageId).HasMaxLength(200);

        builder.Property(record => record.Channel).HasConversion<int>();
        builder.Property(record => record.Priority).HasConversion<int>();
        builder.Property(record => record.Status).HasConversion<int>();

        // Dispatcher her turda tam bu şekilde sorguluyor.
        builder.HasIndex(record => new { record.Status, record.NextAttemptAt });
        builder.HasIndex(record => record.OwnerUserId);

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(record => record.OwnerUserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(record => record.ChannelConfig)
            .WithMany()
            .HasForeignKey(record => record.ChannelConfigId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
