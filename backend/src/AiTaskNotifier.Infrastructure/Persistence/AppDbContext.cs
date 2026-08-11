using System.Reflection;
using AiTaskNotifier.Application.Abstractions.Security;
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
    private readonly ICurrentActor? _actor;

    /// <summary>Yeni bir <see cref="AppDbContext"/> oluşturur.</summary>
    /// <param name="options">EF Core seçenekleri.</param>
    /// <param name="clock">Zaman kaynağı; denetim damgaları için kullanılır.</param>
    /// <param name="actor">
    /// İsteği yapan taraf; veri yalıtımı filtresi bunu okur. İsteğe bağlıdır: arka plan
    /// servisleri ve tasarım zamanı araçları (<c>dotnet ef</c>) bir HTTP bağlamı olmadan
    /// bağlam kurar, orada bağımlılık çözülemezse yalıtım kapalı çalışır.
    /// </param>
    public AppDbContext(
        DbContextOptions<AppDbContext> options,
        IDateTimeProvider clock,
        ICurrentActor? actor = null)
        : base(options)
    {
        _clock = clock;
        _actor = actor;
    }

    /// <summary>
    /// İsteğin ait olduğu kullanıcı. Sorgu filtreleri bunu her sorgu çalıştırmasında
    /// parametre olarak okur; <see langword="null"/> ise yalıtım uygulanmaz.
    /// </summary>
    /// <remarks>
    /// Değeri bir alanda önbelleğe almak yanlış olurdu: bağlam, kimlik doğrulama
    /// tamamlanmadan önce (API anahtarını okuyan sorgu sırasında) çözülüyor ve o anda
    /// kullanıcı henüz belli değil.
    /// </remarks>
    public Guid? CurrentUserId => _actor?.UserId;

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

    /// <summary>Parola sıfırlama belirteçleri.</summary>
    public DbSet<PasswordResetToken> PasswordResetTokens => Set<PasswordResetToken>();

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
        ApplyOwnershipFilters(modelBuilder);
        ApplySqliteDateTimeOffsetConversion(modelBuilder);
        base.OnModelCreating(modelBuilder);
    }

    /// <summary>
    /// Sahiplik yalıtımını tek noktadan kurar: bir kullanıcı bağlamı varsa yalnızca ona
    /// ait satırlar görünür.
    /// </summary>
    /// <remarks>
    /// Filtre depo sorgularına tek tek yazılmıyor: yalıtımı unutmak mümkün olmasın diye
    /// modelin kendisine bağlanıyor. Filtreyi bilinçli olarak atlaması gereken tek yer
    /// arka plan servislerinin kullandığı sorgulardır ve orada <c>IgnoreQueryFilters</c>
    /// açıkça yazılır.
    ///
    /// <para>
    /// <see cref="TaskLog"/> ve <see cref="TaskStatusHistory"/> filtre almaz: bu satırlara
    /// yalnızca görev kimliği üzerinden erişiliyor ve görev sorgusu zaten filtreli, yani
    /// başkasının görevinin kimliği hiçbir zaman ele geçmiyor.
    /// </para>
    /// </remarks>
    private void ApplyOwnershipFilters(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<TaskRun>()
            .HasQueryFilter(task => CurrentUserId == null || task.OwnerUserId == CurrentUserId);

        modelBuilder.Entity<ApiKey>()
            .HasQueryFilter(apiKey => CurrentUserId == null || apiKey.OwnerUserId == CurrentUserId);

        modelBuilder.Entity<NotificationChannelConfig>()
            .HasQueryFilter(config => CurrentUserId == null || config.OwnerUserId == CurrentUserId);

        modelBuilder.Entity<NotificationRecord>()
            .HasQueryFilter(record => CurrentUserId == null || record.OwnerUserId == CurrentUserId);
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
        StampOwner();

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

    /// <summary>
    /// Yeni eklenen sahipli kayıtlara isteğin kullanıcısını damgalar. Her servisin bunu
    /// tek tek hatırlaması gerekseydi, unutulan bir yer kaydı hiç kimsenin göremeyeceği
    /// hâle getirirdi.
    /// </summary>
    /// <remarks>
    /// Zaten sahip taşıyan kayda dokunulmaz: arka planda üretilen bildirimler sahibini
    /// açıkça yazar ve orada damgalanacak bir kullanıcı bağlamı yoktur.
    /// </remarks>
    private void StampOwner()
    {
        if (CurrentUserId is not { } userId)
        {
            return;
        }

        foreach (var entry in ChangeTracker.Entries<IOwnedEntity>())
        {
            if (entry.State == EntityState.Added && entry.Entity.OwnerUserId is null)
            {
                entry.Entity.OwnerUserId = userId;
            }
        }
    }
}
