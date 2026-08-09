using AiTaskNotifier.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AiTaskNotifier.Infrastructure.Persistence.Configurations;

/// <summary>
/// <see cref="TaskStatusHistory"/> eşlemesi.
/// </summary>
public sealed class TaskStatusHistoryConfiguration : IEntityTypeConfiguration<TaskStatusHistory>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<TaskStatusHistory> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("TaskStatusHistory");
        builder.HasKey(history => history.Id);

        builder.Property(history => history.Note).HasMaxLength(4000);
        builder.Property(history => history.FromStatus).HasConversion<int>();
        builder.Property(history => history.ToStatus).HasConversion<int>();

        builder.HasIndex(history => new { history.TaskRunId, history.OccurredAt });
    }
}
