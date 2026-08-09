using AiTaskNotifier.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AiTaskNotifier.Infrastructure.Persistence.Configurations;

/// <summary>
/// <see cref="TaskRun"/> eşlemesi.
/// </summary>
public sealed class TaskRunConfiguration : IEntityTypeConfiguration<TaskRun>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<TaskRun> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("TaskRuns");
        builder.HasKey(task => task.Id);

        builder.Property(task => task.Title).IsRequired().HasMaxLength(300);
        builder.Property(task => task.Description).HasMaxLength(4000);
        builder.Property(task => task.Summary).HasMaxLength(4000);
        builder.Property(task => task.ExternalId).HasMaxLength(200);
        builder.Property(task => task.Project).HasMaxLength(200);
        builder.Property(task => task.Branch).HasMaxLength(200);
        builder.Property(task => task.CommitSha).HasMaxLength(100);
        builder.Property(task => task.MachineName).HasMaxLength(200);
        builder.Property(task => task.AgentName).HasMaxLength(200);
        builder.Property(task => task.AiModel).HasMaxLength(200);
        builder.Property(task => task.PromptName).HasMaxLength(200);
        builder.Property(task => task.ErrorMessage).HasMaxLength(4000);
        builder.Property(task => task.ErrorFile).HasMaxLength(500);

        builder.Property(task => task.Status).HasConversion<int>();
        builder.Property(task => task.Kind).HasConversion<int>();
        builder.Property(task => task.Priority).HasConversion<int>();

        // Dashboard sorguları bu sütunlar üzerinden filtreliyor.
        builder.HasIndex(task => task.Status);
        builder.HasIndex(task => task.StartedAt);
        builder.HasIndex(task => task.Project);
        // Çift tırnak hem SQLite hem PostgreSQL'de geçerli tanımlayıcı sözdizimidir.
        builder.HasIndex(task => task.ExternalId).IsUnique().HasFilter("\"ExternalId\" IS NOT NULL");

        builder.HasMany(task => task.Logs)
            .WithOne(log => log.TaskRun!)
            .HasForeignKey(log => log.TaskRunId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasMany(task => task.StatusHistory)
            .WithOne(history => history.TaskRun!)
            .HasForeignKey(history => history.TaskRunId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasMany(task => task.Notifications)
            .WithOne(notification => notification.TaskRun!)
            .HasForeignKey(notification => notification.TaskRunId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
