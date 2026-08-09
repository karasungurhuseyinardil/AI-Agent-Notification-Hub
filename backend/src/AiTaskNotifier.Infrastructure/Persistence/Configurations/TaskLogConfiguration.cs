using AiTaskNotifier.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AiTaskNotifier.Infrastructure.Persistence.Configurations;

/// <summary>
/// <see cref="TaskLog"/> eşlemesi.
/// </summary>
public sealed class TaskLogConfiguration : IEntityTypeConfiguration<TaskLog>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<TaskLog> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("TaskLogs");
        builder.HasKey(log => log.Id);

        builder.Property(log => log.Message).IsRequired().HasMaxLength(8000);
        builder.Property(log => log.Source).HasMaxLength(200);
        builder.Property(log => log.Level).HasConversion<int>();

        builder.HasIndex(log => new { log.TaskRunId, log.CreatedAt });
    }
}
