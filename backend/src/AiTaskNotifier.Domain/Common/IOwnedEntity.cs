namespace AiTaskNotifier.Domain.Common;

/// <summary>
/// Bir kullanıcıya ait olan varlıkları işaretler. Sahip alanı
/// <c>DbContext.SaveChanges</c> sırasında merkezî olarak damgalanır ve okuma sorguları
/// global bir filtreyle bu alana göre daraltılır.
/// </summary>
/// <remarks>
/// Alan <see langword="null"/> olabilir ve bu bir eksiklik değil, bilinçli bir kip:
/// yerel ve taşınabilir kurulumda hiç kullanıcı tanımlanmaz. O kurulumlarda panel zaten
/// yalnızca localhost'tan erişilebilir; sahipsiz kayıtlar filtreye takılmaz ve exe
/// giriş ekranı olmadan çalışmaya devam eder.
/// </remarks>
public interface IOwnedEntity
{
    /// <summary>Kaydın sahibi olan kullanıcı; kullanıcısız kurulumda <see langword="null"/>.</summary>
    Guid? OwnerUserId { get; set; }
}
