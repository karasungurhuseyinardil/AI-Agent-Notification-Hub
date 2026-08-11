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

        // Her sorgu sahiplik filtresinden geçiyor; sütun indekssiz kalırsa filtre tam
        // tablo taramasına dönerdi.
        builder.HasIndex(task => task.OwnerUserId);

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(task => task.OwnerUserId)
            .OnDelete(DeleteBehavior.Restrict);

        // Benzersizlik sahip başına: iki kullanıcının agent'ı aynı dış kimliği üretirse
        // (aynı depoda aynı oturum kimliği) biri diğerinin görevine bağlanmamalı.
        //
        // Sütun sırası bilinçli olarak ExternalId ile başlıyor. Ters sırada EF bunu
        // yukarıdaki tek sütunluk OwnerUserId indeksini "kapsıyor" sayıp o indeksi hiç
        // üretmez — oysa bu indeks kısmi (ExternalId dolu satırlar), yani sahiplik
        // filtresinin sorgularına hizmet edemez ve filtre tam tablo taramasına düşerdi.
        //
        // Çift tırnak hem SQLite hem PostgreSQL'de geçerli tanımlayıcı sözdizimidir.
        builder.HasIndex(task => new { task.ExternalId, task.OwnerUserId })
            .IsUnique()
            .HasFilter("\"ExternalId\" IS NOT NULL");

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
