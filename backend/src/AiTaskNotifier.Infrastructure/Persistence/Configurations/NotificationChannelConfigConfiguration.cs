using AiTaskNotifier.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AiTaskNotifier.Infrastructure.Persistence.Configurations;

/// <summary>
/// <see cref="NotificationChannelConfig"/> eşlemesi.
/// </summary>
public sealed class NotificationChannelConfigConfiguration : IEntityTypeConfiguration<NotificationChannelConfig>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<NotificationChannelConfig> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("NotificationChannels");
        builder.HasKey(config => config.Id);

        builder.Property(config => config.Name).IsRequired().HasMaxLength(200);
        builder.Property(config => config.SettingsJson).IsRequired().HasMaxLength(4000);
        builder.Property(config => config.TriggerStatuses).HasMaxLength(500);

        builder.Property(config => config.Channel).HasConversion<int>();
        builder.Property(config => config.MinimumPriority).HasConversion<int>();

        builder.HasIndex(config => new { config.Channel, config.IsEnabled });
        builder.HasIndex(config => config.OwnerUserId);

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(config => config.OwnerUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
