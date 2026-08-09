using System.Reflection;
using AiTaskNotifier.Application.Abstractions.Time;
using AiTaskNotifier.Domain.Common;
using AiTaskNotifier.Domain.Entities;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace AiTaskNotifier.Infrastructure.Persistence;

/// <summary>
/// Uygulamanın EF Core bağlamı. Sağlayıcıya özgü hiçbir SQL burada yoktur;
/// SQLite'tan PostgreSQL'e geçiş yalnızca kayıt satırının değişmesini gerektirir.
/// </summary>
public sealed class AppDbContext : DbContext, IDataProtectionKeyContext
{
    private readonly IDateTimeProvider _clock;

    /// <summary>Yeni bir <see cref="AppDbContext"/> oluşturur.</summary>
    /// <param name="options">EF Core seçenekleri.</param>
    /// <param name="clock">Zaman kaynağı; denetim damgaları için kullanılır.</param>
    public AppDbContext(DbContextOptions<AppDbContext> options, IDateTimeProvider clock)
        : base(options)
    {
        _clock = clock;
    }

    /// <summary>Görev kayıtları.</summary>
    public DbSet<TaskRun> TaskRuns => Set<TaskRun>();

    /// <summary>Görev log satırları.</summary>
    public DbSet<TaskLog> TaskLogs => Set<TaskLog>();

    /// <summary>Görev durum geçişleri.</summary>
    public DbSet<TaskStatusHistory> TaskStatusHistory => Set<TaskStatusHistory>();

    /// <summary>Bildirim outbox kayıtları.</summary>
    public DbSet<NotificationRecord> Notifications => Set<NotificationRecord>();

    /// <summary>Bildirim kanalı yapılandırmaları.</summary>
    public DbSet<NotificationChannelConfig> NotificationChannels => Set<NotificationChannelConfig>();

    /// <summary>API anahtarları.</summary>
    public DbSet<ApiKey> ApiKeys => Set<ApiKey>();

    /// <summary>Panele giriş yapan kullanıcılar.</summary>
    public DbSet<User> Users => Set<User>();

    /// <summary>
    /// Oturum çerezini imzalayan anahtarlar. Veritabanında durmaları şart: yönetilen
    /// barındırmada kapsayıcı her uyandığında dosya sistemi sıfırlanır, anahtarlar orada
    /// tutulsaydı her yeniden başlatma tüm oturumları düşürürdü.
    /// </summary>
    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();

    /// <summary>Denetim kayıtları.</summary>
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);

        modelBuilder.ApplyConfigurationsFromAssembly(Assembly.GetExecutingAssembly());
        ApplySqliteDateTimeOffsetConversion(modelBuilder);
        base.OnModelCreating(modelBuilder);
    }

    /// <summary>
    /// SQLite'ın <see cref="DateTimeOffset"/> için yerel bir tipi yoktur; varsayılan metin
    /// eşlemesinde karşılaştırma ve sıralama LINQ'e çevrilemez. Bu yüzden SQLite'ta tüm
    /// <see cref="DateTimeOffset"/> alanları sıralamayı koruyan ikili biçimde saklanır.
    /// PostgreSQL'e geçildiğinde bu dönüşüm otomatik olarak devre dışı kalır.
    /// </summary>
    private void ApplySqliteDateTimeOffsetConversion(ModelBuilder modelBuilder)
    {
        if (!Database.IsSqlite())
        {
            return;
        }

        var converter = new DateTimeOffsetToBinaryConverter();

        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            foreach (var property in entityType.GetProperties())
            {
                if (property.ClrType == typeof(DateTimeOffset) || property.ClrType == typeof(DateTimeOffset?))
                {
                    property.SetValueConverter(converter);
                }
            }
        }
    }

    /// <inheritdoc />
    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        StampAuditFields();
        return base.SaveChangesAsync(cancellationToken);
    }

    /// <inheritdoc />
    public override int SaveChanges()
    {
        StampAuditFields();
        return base.SaveChanges();
    }

    /// <summary>
    /// <see cref="IAuditableEntity"/> uygulayan varlıkların zaman damgalarını merkezî olarak set eder.
    /// Böylece her servis bunu tek tek hatırlamak zorunda kalmaz.
    /// </summary>
    private void StampAuditFields()
    {
        var now = _clock.UtcNow;

        foreach (var entry in ChangeTracker.Entries<IAuditableEntity>())
        {
            switch (entry.State)
            {
                case EntityState.Added:
                    entry.Entity.CreatedAt = entry.Entity.CreatedAt == default ? now : entry.Entity.CreatedAt;
                    break;

                case EntityState.Modified:
                    entry.Entity.UpdatedAt = now;
                    break;
            }
        }
    }
}
