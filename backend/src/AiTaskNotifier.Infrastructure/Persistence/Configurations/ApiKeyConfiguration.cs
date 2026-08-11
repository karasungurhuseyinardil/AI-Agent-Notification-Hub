using AiTaskNotifier.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AiTaskNotifier.Infrastructure.Persistence.Configurations;

/// <summary>
/// <see cref="ApiKey"/> eşlemesi.
/// </summary>
public sealed class ApiKeyConfiguration : IEntityTypeConfiguration<ApiKey>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<ApiKey> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("ApiKeys");
        builder.HasKey(apiKey => apiKey.Id);

        builder.Property(apiKey => apiKey.Name).IsRequired().HasMaxLength(200);
        builder.Property(apiKey => apiKey.KeyHash).IsRequired().HasMaxLength(100);
        builder.Property(apiKey => apiKey.Last4).IsRequired().HasMaxLength(8);
        builder.Property(apiKey => apiKey.Scopes).HasConversion<int>();

        // Kimlik doğrulama her istekte bu indeksi kullanıyor.
        builder.HasIndex(apiKey => apiKey.KeyHash).IsUnique();
        builder.HasIndex(apiKey => apiKey.OwnerUserId);

        // Restrict: sahibi olan bir anahtar, kullanıcı kaydı silinerek sessizce
        // sahipsizleştirilemesin. Erişim kesme yolu hesabı pasife almaktır.
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(apiKey => apiKey.OwnerUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
