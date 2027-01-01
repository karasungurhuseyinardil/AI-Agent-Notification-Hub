using AiTaskNotifier.Domain.Enums;

namespace AiTaskNotifier.Application.Contracts.Tasks;

/// <summary>
/// Yeni görev açma isteği. Yalnızca <see cref="Title"/> zorunludur —
/// bir agent'ın tek satırla task açabilmesi bilinçli bir tasarım hedefidir.
/// </summary>
/// <param name="Title">Görev başlığı.</param>
/// <param name="Description">Ayrıntılı açıklama.</param>
/// <param name="Kind">Görev türü. Belirtilmezse <see cref="TaskKind.Other"/>.</param>
/// <param name="Status">Başlangıç durumu. Belirtilmezse <see cref="TaskRunStatus.Running"/>.</param>
/// <param name="Priority">Bildirim önceliği.</param>
/// <param name="ExternalId">Idempotency anahtarı; aynı değerle ikinci istek mevcut görevi döner.</param>
/// <param name="Project">Proje/depo adı.</param>
/// <param name="Branch">Git dalı.</param>
/// <param name="CommitSha">Git commit SHA'sı.</param>
/// <param name="MachineName">Makine adı.</param>
/// <param name="AgentName">Agent adı.</param>
/// <param name="AiModel">AI modeli.</param>
/// <param name="PromptName">Prompt adı.</param>
/// <param name="Metadata">Serbest biçimli ek veri.</param>
/// <param name="TimeoutMinutes">
/// Sessizlik toleransı (dakika). Belirtilmezse sistem varsayılanı, <c>0</c> verilirse
/// zaman aşımı devre dışı.
/// </param>
/// <param name="Notify">Görev açılışında bildirim gönderilsin mi.</param>
/// <param name="OccurredAt">
/// Olayın gerçekleştiği an. Olayı biriktirip sonra yollayan istemciler verir; verilmezse
/// isteğin geldiği an sayılır.
/// </param>
public sealed record CreateTaskRunRequest(
    string Title,
    string? Description = null,
    TaskKind? Kind = null,
    TaskRunStatus? Status = null,
    NotificationPriority? Priority = null,
    string? ExternalId = null,
    string? Project = null,
    string? Branch = null,
    string? CommitSha = null,
    string? MachineName = null,
    string? AgentName = null,
    string? AiModel = null,
    string? PromptName = null,
    Dictionary<string, string>? Metadata = null,
    int? TimeoutMinutes = null,
    bool Notify = false,
    DateTimeOffset? OccurredAt = null);

/// <summary>
/// Görevin bağlam ve sayaç alanlarını günceller. <see langword="null"/> alanlar dokunulmadan bırakılır.
/// </summary>
/// <param name="Title">Yeni başlık.</param>
/// <param name="Description">Yeni açıklama.</param>
/// <param name="Kind">Yeni tür.</param>
/// <param name="Priority">Yeni öncelik.</param>
/// <param name="Project">Proje/depo adı.</param>
/// <param name="Branch">Git dalı.</param>
/// <param name="CommitSha">Git commit SHA'sı.</param>
/// <param name="ChangedFileCount">Değişen dosya sayısı.</param>
/// <param name="TestsPassed">Geçen test sayısı.</param>
/// <param name="TestsTotal">Toplam test sayısı.</param>
/// <param name="InputTokens">Girdi token sayısı.</param>
/// <param name="OutputTokens">Çıktı token sayısı.</param>
/// <param name="CacheCreationTokens">Önbelleğe yazılan girdi token sayısı.</param>
/// <param name="CacheReadTokens">Önbellekten okunan girdi token sayısı.</param>
/// <param name="CostUsd">Tahmini maliyet. Verilmezse model ve token sayılarından hesaplanır.</param>
/// <param name="AiModel">Kullanılan AI modeli. Görev açıldıktan sonra da bildirilebilir.</param>
/// <param name="Metadata">Serbest biçimli ek veri.</param>
/// <param name="TimeoutMinutes">Sessizlik toleransı (dakika).</param>
public sealed record UpdateTaskRunRequest(
    string? Title = null,
    string? Description = null,
    TaskKind? Kind = null,
    NotificationPriority? Priority = null,
    string? Project = null,
    string? Branch = null,
    string? CommitSha = null,
    int? ChangedFileCount = null,
    int? TestsPassed = null,
    int? TestsTotal = null,
    long? InputTokens = null,
    long? OutputTokens = null,
    long? CacheCreationTokens = null,
    long? CacheReadTokens = null,
    decimal? CostUsd = null,
    string? AiModel = null,
    Dictionary<string, string>? Metadata = null,
    int? TimeoutMinutes = null);

/// <summary>
/// Durum güncelleme isteği. Durum adı büyük/küçük harf ve ayırıcı toleranslı çözülür
/// ("tests_running", "TestsRunning", "tests running" hepsi geçerlidir).
/// </summary>
/// <param name="Status">Hedef durum adı.</param>
/// <param name="Message">Geçişe iliştirilecek not; aynı zamanda log satırı olarak yazılır.</param>
/// <param name="ErrorMessage">Hata mesajı.</param>
/// <param name="Notify">
/// Bildirim davranışı: <see langword="true"/> zorla gönder, <see langword="false"/> hiç gönderme,
/// <see langword="null"/> varsayılan kural (yalnızca terminal durumlarda gönder).
/// </param>
/// <param name="OccurredAt">
/// Olayın gerçekleştiği an. Olayı biriktirip sonra yollayan istemciler verir; verilmezse
/// isteğin geldiği an sayılır.
/// </param>
public sealed record UpdateTaskStatusRequest(
    string Status,
    string? Message = null,
    string? ErrorMessage = null,
    bool? Notify = null,
    DateTimeOffset? OccurredAt = null);

/// <summary>
/// Görevi sonlandırma isteği.
/// </summary>
/// <param name="Success">Başarılı mı. <see langword="false"/> ise görev <c>Failed</c> olur.</param>
/// <param name="Summary">Sonuç özeti.</param>
/// <param name="ErrorMessage">Hata mesajı.</param>
/// <param name="ErrorFile">Hatanın oluştuğu dosya.</param>
/// <param name="ErrorLine">Hatanın oluştuğu satır.</param>
/// <param name="ChangedFileCount">Değişen dosya sayısı.</param>
/// <param name="TestsPassed">Geçen test sayısı.</param>
/// <param name="TestsTotal">Toplam test sayısı.</param>
/// <param name="InputTokens">Girdi token sayısı.</param>
/// <param name="OutputTokens">Çıktı token sayısı.</param>
/// <param name="CacheCreationTokens">Önbelleğe yazılan girdi token sayısı.</param>
/// <param name="CacheReadTokens">Önbellekten okunan girdi token sayısı.</param>
/// <param name="CostUsd">Tahmini maliyet. Verilmezse model ve token sayılarından hesaplanır.</param>
/// <param name="AiModel">
/// Kullanılan AI modeli. Görev açılırken model çoğu zaman bilinmiyor — oturumu başlatan
/// hook henüz hiçbir yanıt görmemiş oluyor — bu yüzden bitişte de kabul ediliyor;
/// yoksa maliyet fiyatlandırılamazdı.
/// </param>
/// <param name="Metadata">Serbest biçimli ek veri.</param>
/// <param name="Notify">Bildirim gönderilsin mi. Varsayılan: evet.</param>
/// <param name="InterruptedByUser">Yanıtı kullanıcı yarıda kestiyse <see langword="true"/>.</param>
/// <param name="OccurredAt">
/// Olayın gerçekleştiği an. Olayı biriktirip sonra yollayan istemciler verir; verilmezse
/// isteğin geldiği an sayılır.
/// </param>
public sealed record CompleteTaskRunRequest(
    bool Success = true,
    string? Summary = null,
    string? ErrorMessage = null,
    string? ErrorFile = null,
    int? ErrorLine = null,
    int? ChangedFileCount = null,
    int? TestsPassed = null,
    int? TestsTotal = null,
    long? InputTokens = null,
    long? OutputTokens = null,
    long? CacheCreationTokens = null,
    long? CacheReadTokens = null,
    decimal? CostUsd = null,
    string? AiModel = null,
    Dictionary<string, string>? Metadata = null,
    bool? Notify = null,
    bool? InterruptedByUser = null,
    DateTimeOffset? OccurredAt = null);

/// <summary>Görev iptal isteği.</summary>
/// <param name="Reason">İptal gerekçesi.</param>
/// <param name="Notify">Bildirim gönderilsin mi.</param>
public sealed record CancelTaskRunRequest(string? Reason = null, bool? Notify = null);

/// <summary>Göreve log satırı ekleme isteği.</summary>
/// <param name="Message">Log içeriği.</param>
/// <param name="Level">Log seviyesi. Varsayılan <see cref="TaskLogLevel.Information"/>.</param>
/// <param name="Source">Logu üreten bileşen.</param>
public sealed record AddTaskLogRequest(
    string Message,
    TaskLogLevel? Level = null,
    string? Source = null);
