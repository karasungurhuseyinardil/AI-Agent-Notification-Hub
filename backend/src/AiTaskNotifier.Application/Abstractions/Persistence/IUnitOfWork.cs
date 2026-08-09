namespace AiTaskNotifier.Application.Abstractions.Persistence;

/// <summary>
/// Birden çok deponun değişikliklerini tek bir işlemde kalıcı hâle getirir.
/// Outbox kaydının görev güncellemesiyle aynı transaction'da yazılmasını bu sağlar.
/// </summary>
public interface IUnitOfWork
{
    /// <summary>Bekleyen tüm değişiklikleri kaydeder.</summary>
    /// <param name="cancellationToken">İptal belirteci.</param>
    /// <returns>Etkilenen satır sayısı.</returns>
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
