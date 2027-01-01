// ---------------------------------------------------------------------------
// ÜRETİLMİŞ DOSYA — ELLE DÜZENLEMEYİN.
// Kaynak: docs/openapi/swagger.json
// Yeniden üretmek için: npm run api:types
// ---------------------------------------------------------------------------

/** Göreve log satırı ekleme isteği. */
export interface AddTaskLogRequest {
  /** Log içeriği. */
  message: string;
  /** Log seviyesi. Varsayılan AiTaskNotifier.Domain.Enums.TaskLogLevel.Information. */
  level?: TaskLogLevel | null;
  /** Logu üreten bileşen. */
  source?: string | null;
}

/** API anahtarının maskeli temsili. */
export interface ApiKeyResponse {
  /** Kayıt kimliği. */
  id: string;
  /** Ad. */
  name: string;
  /** Maskelenmiş gösterim. */
  maskedKey: string;
  /** API anahtarının yetki kümesi. Bit maskesi olarak saklanır. */
  scopes: ApiKeyScope;
  /** Etkin mi. */
  isActive: boolean;
  /** Geçerlilik bitişi. */
  expiresAt?: string | null;
  /** Son kullanım. */
  lastUsedAt?: string | null;
  /** İptal anı. */
  revokedAt?: string | null;
  /** Oluşturulma anı. */
  createdAt: string;
}

/** API anahtarının yetki kümesi. Bit maskesi olarak saklanır. */
export type ApiKeyScope =
  | 'None'
  | 'TaskRead'
  | 'TaskWrite'
  | 'NotificationSend'
  | 'Agent'
  | 'Admin';

/** Panelin açılışta sorduğu oturum durumu. */
export interface AuthStatusResponse {
  /** Sistemde kullanıcı tanımlı mı; tanımlıysa panel giriş ister. */
  loginRequired: boolean;
  /** İsteği yapanın geçerli bir oturumu var mı. */
  signedIn: boolean;
  /** Kendi kendine kayıt açık mı; panel "Kayıt ol" sekmesini buna bakarak gösterir. */
  registrationEnabled: boolean;
  /** E-posta gönderimi yapılandırılmış mı; panel "Parolamı unuttum" bağlantısını buna bakarak gösterir. SMTP tanımlı değilken bağlantı hiç çıkmaz, çünkü tıklayan kişiye asla ulaşmayacak bir e-posta vaat edilmiş olurdu. */
  passwordResetEnabled: boolean;
}

/** Alınmış bir yedeğin künyesi. */
export interface BackupFile {
  /** Dosya adı. */
  fileName: string;
  /** Boyut (bayt). */
  sizeBytes: number;
  /** Oluşturulma anı (UTC). */
  createdAt: string;
}

/** Yedek listesi yanıtı. */
export interface BackupListResponse {
  /** Bu kurulumda uygulama içinden yedek alınabiliyor mu. */
  isSupported: boolean;
  /** Yedeklerin yazıldığı dizin. */
  directory: string;
  /** Yeniden eskiye doğru yedekler. */
  items: BackupFile[];
}

/** Görev iptal isteği. */
export interface CancelTaskRunRequest {
  /** İptal gerekçesi. */
  reason?: string | null;
  /** Bildirim gönderilsin mi. */
  notify?: boolean | null;
}

/** Parola değiştirme isteği. */
export interface ChangePasswordRequest {
  /** Mevcut parola. */
  currentPassword: string;
  /** Yeni parola. */
  newPassword: string;
}

/** Geçmiş temizleme sonucu. */
export interface ClearNotificationsResponse {
  /** Silinen kayıt sayısı. */
  deletedCount: number;
}

/** Görevi sonlandırma isteği. */
export interface CompleteTaskRunRequest {
  /** Başarılı mı. false ise görev `Failed` olur. */
  success: boolean;
  /** Sonuç özeti. */
  summary?: string | null;
  /** Hata mesajı. */
  errorMessage?: string | null;
  /** Hatanın oluştuğu dosya. */
  errorFile?: string | null;
  /** Hatanın oluştuğu satır. */
  errorLine?: number | null;
  /** Değişen dosya sayısı. */
  changedFileCount?: number | null;
  /** Geçen test sayısı. */
  testsPassed?: number | null;
  /** Toplam test sayısı. */
  testsTotal?: number | null;
  /** Girdi token sayısı. */
  inputTokens?: number | null;
  /** Çıktı token sayısı. */
  outputTokens?: number | null;
  /** Önbelleğe yazılan girdi token sayısı. */
  cacheCreationTokens?: number | null;
  /** Önbellekten okunan girdi token sayısı. */
  cacheReadTokens?: number | null;
  /** Tahmini maliyet. Verilmezse model ve token sayılarından hesaplanır. */
  costUsd?: number | null;
  /** Kullanılan AI modeli. Görev açılırken model çoğu zaman bilinmiyor — oturumu başlatan hook henüz hiçbir yanıt görmemiş oluyor — bu yüzden bitişte de kabul ediliyor; yoksa maliyet fiyatlandırılamazdı. */
  aiModel?: string | null;
  /** Serbest biçimli ek veri. */
  metadata?: Record<string, string> | null;
  /** Bildirim gönderilsin mi. Varsayılan: evet. */
  notify?: boolean | null;
  /** Yanıtı kullanıcı yarıda kestiyse true. */
  interruptedByUser?: boolean | null;
  /** Olayın gerçekleştiği an. Olayı biriktirip sonra yollayan istemciler verir; verilmezse isteğin geldiği an sayılır. */
  occurredAt?: string | null;
}

/** Yeni API anahtarı isteği. */
export interface CreateApiKeyRequest {
  /** Anahtarın adı. */
  name: string;
  /** Yetki kümesi. Boşsa AiTaskNotifier.Domain.Enums.ApiKeyScope.Agent. */
  scopes?: ApiKeyScope | null;
  /** Geçerlilik bitişi. */
  expiresAt?: string | null;
}

/** Yeni üretilen anahtar. Ham değer yalnızca bu yanıtta döner, bir daha gösterilemez. */
export interface CreatedApiKeyResponse {
  /** Kayıt kimliği. */
  id: string;
  /** Ad. */
  name: string;
  /** Ham anahtar — güvenli bir yere kaydedin. */
  key: string;
  /** API anahtarının yetki kümesi. Bit maskesi olarak saklanır. */
  scopes: ApiKeyScope;
  /** Geçerlilik bitişi. */
  expiresAt?: string | null;
  /** Oluşturulma anı. */
  createdAt: string;
}

/** Yeni görev açma isteği. Yalnızca AiTaskNotifier.Application.Contracts.Tasks.CreateTaskRunRequest.Title zorunludur — bir agent'ın tek satırla task açabilmesi bilinçli bir tasarım hedefidir. */
export interface CreateTaskRunRequest {
  /** Görev başlığı. */
  title: string;
  /** Ayrıntılı açıklama. */
  description?: string | null;
  /** Görev türü. Belirtilmezse AiTaskNotifier.Domain.Enums.TaskKind.Other. */
  kind?: TaskKind | null;
  /** Başlangıç durumu. Belirtilmezse AiTaskNotifier.Domain.Enums.TaskRunStatus.Running. */
  status?: TaskRunStatus | null;
  /** Bildirim önceliği. */
  priority?: NotificationPriority | null;
  /** Idempotency anahtarı; aynı değerle ikinci istek mevcut görevi döner. */
  externalId?: string | null;
  /** Proje/depo adı. */
  project?: string | null;
  /** Git dalı. */
  branch?: string | null;
  /** Git commit SHA'sı. */
  commitSha?: string | null;
  /** Makine adı. */
  machineName?: string | null;
  /** Agent adı. */
  agentName?: string | null;
  /** AI modeli. */
  aiModel?: string | null;
  /** Prompt adı. */
  promptName?: string | null;
  /** Serbest biçimli ek veri. */
  metadata?: Record<string, string> | null;
  /** Sessizlik toleransı (dakika). Belirtilmezse sistem varsayılanı, `0` verilirse zaman aşımı devre dışı. */
  timeoutMinutes?: number | null;
  /** Görev açılışında bildirim gönderilsin mi. */
  notify: boolean;
  /** Olayın gerçekleştiği an. Olayı biriktirip sonra yollayan istemciler verir; verilmezse isteğin geldiği an sayılır. */
  occurredAt?: string | null;
}

/** Yeni kullanıcı isteği. Yalnızca AiTaskNotifier.Domain.Enums.UserRole.Admin çağırabilir. */
export interface CreateUserRequest {
  /** Giriş kimliği. */
  email: string;
  /** Başlangıç parolası. */
  password: string;
  /** Panelde gösterilen ad; boşsa e-postanın kullanıcı adı kısmı kullanılır. */
  displayName?: string | null;
  /** Rolü; verilmezse AiTaskNotifier.Domain.Enums.UserRole.Member. */
  role?: UserRole | null;
}

/** Oturum açmış kullanıcı. */
export interface CurrentUserResponse {
  /** Kullanıcı kimliği. */
  id: string;
  /** Giriş kimliği. */
  email: string;
  /** Panelde gösterilen ad. */
  displayName: string;
  /** Panel kullanıcısının rolü. Rol yalnızca kullanıcı yönetimine erişimi belirler; görev, anahtar ve bildirim verisi her iki rolde de yalnızca kendi sahibine görünür. */
  role: UserRole;
  /** Bir önceki giriş anı (UTC). */
  lastLoginAt?: string | null;
}

/** Bir günün özeti. */
export interface DailyTaskTrendPoint {
  /** Günün UTC tarihi (`yyyy-MM-dd`). */
  date: string;
  /** O gün başlayan görev sayısı. */
  totalCount: number;
  /** Başarıyla biten görev sayısı. */
  succeededCount: number;
  /** Hata ve zaman aşımı sayısı. */
  failedCount: number;
  /** Başarı oranı (0-1); biten görev yoksa 0. */
  successRate: number;
  /** Süresi ölçülmüş görevlerin ortalaması. */
  averageDurationMs: number;
}

/** Dashboard ekranının tek istekte ihtiyaç duyduğu her şey. */
export interface DashboardStatsResponse {
  /** Çalışan görev sayısı. */
  activeCount: number;
  /** Henüz başlamamış görev sayısı. */
  pendingCount: number;
  /** Bekleyen görev sayısı. */
  waitingCount: number;
  /** Başarılı görev sayısı. */
  succeededCount: number;
  /** Hatalı görev sayısı (zaman aşımı dâhil). */
  failedCount: number;
  /** İptal edilmiş görev sayısı. */
  cancelledCount: number;
  /** Toplam görev sayısı. */
  totalCount: number;
  /** Bugünkü görev sayısı. */
  todayCount: number;
  /** Toplam çalışma süresi. */
  totalDurationMs: number;
  /** Ortalama görev süresi. */
  averageDurationMs: number;
  /** Başarı oranı (0-1). */
  successRate: number;
  /** En uzun süren görev. */
  longestTask?: TaskRunSummaryResponse | null;
  /** En son hata alan görev. */
  latestFailure?: TaskRunSummaryResponse | null;
  /** Son görevler. */
  recentTasks: TaskRunSummaryResponse[];
  /** Bildirim kuyruğu sağlığı. */
  notifications: NotificationHealth;
  /** Gün ve hafta token tüketimi. */
  tokenUsage: TokenUsageSummary;
  /** İstatistiğin üretildiği an. */
  generatedAt: string;
}

/** Kayıtlı cihaz. */
export interface DeviceResponse {
  /** Cihazın kanal kimliği. */
  id: string;
  /** Cihaz adı. */
  name: string;
  /** Bildirim alıyor mu. */
  isEnabled: boolean;
}

/** Aynı imzaya düşen hataların toplamı. */
export interface ErrorGroup {
  /** Sınıflandırma anahtarı; genelde istisna tipi. */
  signature: string;
  /** Pencerede kaç kez görüldüğü. */
  count: number;
  /** En son ne zaman görüldüğü. */
  lastSeenAt: string;
  /** Örnek hata metni (kırpılmış). */
  sampleMessage: string;
}

/** Parola sıfırlama bağlantısı isteği. */
export interface ForgotPasswordRequest {
  /** Hesabın e-postası. */
  email: string;
}

/** Giriş isteği. */
export interface LoginRequest {
  /** Giriş kimliği. */
  email: string;
  /** Parola. */
  password: string;
}

/** Sistem bilgisi yanıtı. */
export interface MetaResponse {
  /** Ürün adı. */
  name: string;
  /** Sürüm. */
  version: string;
  /** Geçerli görev durumları. */
  taskStatuses: string[];
  /** Geçerli görev türleri. */
  taskKinds: string[];
  /** Geçerli log seviyeleri. */
  logLevels: string[];
  /** Tanımlı bildirim kanalları. */
  notificationChannels: string[];
  /** Geçerli öncelikler. */
  notificationPriorities: string[];
}

/** Bildirimin gönderileceği kanal. Her değer bir `INotificationProvider` ile eşleşir. */
export type NotificationChannel =
  | 'Ntfy'
  | 'Telegram'
  | 'Discord'
  | 'Slack'
  | 'Email'
  | 'WhatsApp'
  | 'Webhook'
  | 'GitHub'
  | 'GitLab'
  | 'MobileApp';

/** Kanal yapılandırmasının dış temsili. */
export interface NotificationChannelResponse {
  /** Kayıt kimliği. */
  id: string;
  /** Bildirimin gönderileceği kanal. Her değer bir `INotificationProvider` ile eşleşir. */
  channel: NotificationChannel;
  /** Ad. */
  name: string;
  /** Etkin mi. */
  isEnabled: boolean;
  /** Kanala özgü ayarlar (gizli alanlar maskelenir). */
  settings: Record<string, string>;
  /** Tetikleyici durumlar. */
  triggerStatuses: TaskRunStatus[];
  /** Kanal bağımsız bildirim önceliği. Sağlayıcılar bunu kendi ölçeklerine çevirir. */
  minimumPriority: NotificationPriority;
  /** Bu kanal için kayıtlı bir sağlayıcı var mı. */
  isProviderRegistered: boolean;
}

/** Outbox kaydının teslim durumu. */
export type NotificationDeliveryStatus =
  | 'Pending'
  | 'Sending'
  | 'Sent'
  | 'Failed'
  | 'Cancelled';

/** Bildirim kuyruğunun anlık sağlığı. */
export interface NotificationHealth {
  /** Gönderilmeyi bekleyen kayıt sayısı. */
  pending: number;
  /** Başarıyla gönderilmiş kayıt sayısı. */
  sent: number;
  /** Tüm denemeleri tükenmiş kayıt sayısı. */
  failed: number;
  /** Son başarılı gönderim anı. */
  lastSentAt?: string | null;
  /** Son hata mesajı. */
  lastError?: string | null;
  /** Son 24 saatte gönderilemeyen kayıt sayısı. */
  recentlyFailed: number;
  /** Son 24 saatte gönderilemeyen son kaydın hatası. */
  recentError?: string | null;
}

/** Kanal bağımsız bildirim önceliği. Sağlayıcılar bunu kendi ölçeklerine çevirir. */
export type NotificationPriority =
  | 'Min'
  | 'Low'
  | 'Default'
  | 'High'
  | 'Urgent';

/** Bildirim kaydının dış temsili. */
export interface NotificationResponse {
  /** Kayıt kimliği. */
  id: string;
  /** İlişkili görev. */
  taskRunId?: string | null;
  /** Bildirimin gönderileceği kanal. Her değer bir `INotificationProvider` ile eşleşir. */
  channel: NotificationChannel;
  /** Başlık. */
  title: string;
  /** Gövde. */
  body: string;
  /** Kanal bağımsız bildirim önceliği. Sağlayıcılar bunu kendi ölçeklerine çevirir. */
  priority: NotificationPriority;
  /** Outbox kaydının teslim durumu. */
  status: NotificationDeliveryStatus;
  /** Deneme sayısı. */
  attemptCount: number;
  /** Gönderim anı. */
  sentAt?: string | null;
  /** Son hata. */
  lastError?: string | null;
  /** Kuyruğa alınma anı. */
  createdAt: string;
  /** Bildirime dokununca açılacak adres; tanımlı değilse boş. */
  clickUrl?: string | null;
}

/** Sayfalı sorgu sonucu. */
export interface NotificationResponsePagedResult {
  /** Bu sayfadaki öğeler. */
  items: NotificationResponse[];
  /** 1 tabanlı sayfa numarası. */
  page: number;
  /** Sayfa başına öğe sayısı. */
  pageSize: number;
  /** Filtreye uyan toplam öğe sayısı. */
  totalCount: number;
  /** Toplam sayfa sayısı. */
  totalPages: number;
  /** Sonraki sayfa var mı. */
  hasNextPage: boolean;
  /** Önceki sayfa var mı. */
  hasPreviousPage: boolean;
}

/** Mobil uygulamanın Firebase istemci ayarları. */
export interface PushClientConfigResponse {
  /** Sunucu anlık bildirim gönderebiliyor mu. */
  enabled: boolean;
  /** Firebase proje kimliği. */
  projectId?: string | null;
  /** Android uygulama kimliği. */
  appId?: string | null;
  /** İstemci API anahtarı. */
  apiKey?: string | null;
  /** Gönderen kimliği. */
  senderId?: string | null;
}

/** Telefonu bildirim almak üzere kaydetme isteği. */
export interface RegisterDeviceRequest {
  /** Firebase kurulum kimliği (FID). */
  token: string;
  /** Panelde görünecek cihaz adı. */
  name: string;
  /** Platform (`android` / `ios`). */
  platform?: string | null;
}

/** Kendi kendine kayıt isteği. */
export interface RegisterRequest {
  /** Giriş kimliği. */
  email: string;
  /** Parola. */
  password: string;
  /** Panelde gösterilecek ad; boşsa e-postadan üretilir. */
  displayName?: string | null;
}

/** Sıfırlama bağlantısındaki belirteçle parolayı değiştirme isteği. */
export interface ResetPasswordRequest {
  /** E-postayla gönderilen belirteç. */
  token: string;
  /** Yeni parola. */
  newPassword: string;
}

/** Yöneticinin başka bir kullanıcının parolasını sıfırlaması. */
export interface ResetUserPasswordRequest {
  /** Yeni parola. */
  newPassword: string;
}

/** Kanal yapılandırması oluşturma/güncelleme isteği. */
export interface SaveNotificationChannelRequest {
  /** Bildirimin gönderileceği kanal. Her değer bir `INotificationProvider` ile eşleşir. */
  channel: NotificationChannel;
  /** Ad. */
  name: string;
  /** Etkin mi. */
  isEnabled: boolean;
  /** Kanala özgü ayarlar. */
  settings?: Record<string, string> | null;
  /** Tetikleyici durumlar. Boşsa terminal durumlar kullanılır. */
  triggerStatuses?: TaskRunStatus[] | null;
  /** Alt öncelik eşiği. */
  minimumPriority?: NotificationPriority | null;
}

/** Serbest içerikli bildirim gönderme isteği. */
export interface SendNotificationRequest {
  /** Başlık. */
  title: string;
  /** Gövde. */
  body: string;
  /** Hedef kanal. Boşsa etkin tüm kanallara gider. */
  channel?: NotificationChannel | null;
  /** Öncelik. */
  priority?: NotificationPriority | null;
  /** Etiketler. */
  tags?: string[] | null;
  /** Tıklanınca açılacak adres. */
  clickUrl?: string | null;
  /** İlişkilendirilecek görev. */
  taskRunId?: string | null;
}

/** Analitik ekranının tek istekte ihtiyaç duyduğu her şey. */
export interface TaskAnalyticsResponse {
  /** Pencerenin uzunluğu (gün). */
  days: number;
  /** Pencerenin başlangıcı. */
  fromUtc: string;
  /** Penceredeki görev sayısı. */
  totalCount: number;
  /** Başarılı görev sayısı. */
  succeededCount: number;
  /** Hata ve zaman aşımı sayısı. */
  failedCount: number;
  /** Pencerenin başarı oranı (0-1). */
  successRate: number;
  /** Pencerenin ortalama görev süresi. */
  averageDurationMs: number;
  /** Gün gün trend; görev olmayan günler de sıfırla yer alır. */
  daily: DailyTaskTrendPoint[];
  /** En sık görülen hata sınıfları. */
  topErrors: ErrorGroup[];
  /** İstatistiğin üretildiği an. */
  generatedAt: string;
}

/** Görevin türü. İstatistik ve bildirim ikonu seçimi için kullanılır. */
export type TaskKind =
  | 'Other'
  | 'Build'
  | 'Refactor'
  | 'Test'
  | 'BugFix'
  | 'CodeGeneration'
  | 'Migration'
  | 'Deployment'
  | 'Review'
  | 'Research';

/** Göreve iliştirilen log satırının önem seviyesi. `Microsoft.Extensions.Logging.LogLevel` ile karışmaması için ayrı adlandırıldı. */
export type TaskLogLevel =
  | 'Trace'
  | 'Debug'
  | 'Information'
  | 'Warning'
  | 'Error'
  | 'Critical';

/** Tek log satırı. */
export interface TaskLogResponse {
  /** Log kimliği. */
  id: string;
  /** Göreve iliştirilen log satırının önem seviyesi. `Microsoft.Extensions.Logging.LogLevel` ile karışmaması için ayrı adlandırıldı. */
  level: TaskLogLevel;
  /** İçerik. */
  message: string;
  /** Kaynak. */
  source?: string | null;
  /** Yazım anı. */
  createdAt: string;
}

/** Görevin tam ayrıntısı. */
export interface TaskRunDetailResponse {
  /** Görev kimliği. */
  id: string;
  /** Başlık. */
  title: string;
  /** Açıklama. */
  description?: string | null;
  /** Görevin türü. İstatistik ve bildirim ikonu seçimi için kullanılır. */
  kind: TaskKind;
  /** Bir görevin yaşam döngüsündeki durumu. Sayısal değerler kalıcıdır; değiştirilmemelidir. */
  status: TaskRunStatus;
  /** Kanal bağımsız bildirim önceliği. Sağlayıcılar bunu kendi ölçeklerine çevirir. */
  priority: NotificationPriority;
  /** Dış kimlik. */
  externalId?: string | null;
  /** Proje. */
  project?: string | null;
  /** Dal. */
  branch?: string | null;
  /** Commit. */
  commitSha?: string | null;
  /** Makine. */
  machineName?: string | null;
  /** Agent. */
  agentName?: string | null;
  /** AI modeli. */
  aiModel?: string | null;
  /** Prompt adı. */
  promptName?: string | null;
  /** Başlangıç. */
  startedAt: string;
  /** Bitiş. */
  completedAt?: string | null;
  /** Süre (ms). */
  durationMs?: number | null;
  /** Son yaşam sinyali. */
  lastHeartbeatAt: string;
  /** Sessizlik toleransı (dakika). */
  timeoutMinutes?: number | null;
  /** Sonuç özeti. */
  summary?: string | null;
  /** Görev kullanıcı tarafından durdurulduğu için mi kapandı. */
  interruptedByUser: boolean;
  /** Hata mesajı. */
  errorMessage?: string | null;
  /** Hata dosyası. */
  errorFile?: string | null;
  /** Hata satırı. */
  errorLine?: number | null;
  /** Değişen dosya sayısı. */
  changedFileCount?: number | null;
  /** Geçen test. */
  testsPassed?: number | null;
  /** Toplam test. */
  testsTotal?: number | null;
  /** Girdi token. */
  inputTokens?: number | null;
  /** Çıktı token. */
  outputTokens?: number | null;
  /** Önbelleğe yazılan girdi token. */
  cacheCreationTokens?: number | null;
  /** Önbellekten okunan girdi token. */
  cacheReadTokens?: number | null;
  /** Dört kalemin toplamı. */
  totalTokens?: number | null;
  /** Maliyet. */
  costUsd?: number | null;
  /** Ek veri. */
  metadata?: Record<string, string> | null;
  /** Görev bitti mi. */
  isTerminal: boolean;
  /** Kayıt anı. */
  createdAt: string;
  /** Son güncelleme. */
  updatedAt?: string | null;
  /** Durum geçmişi. */
  statusHistory: TaskStatusHistoryResponse[];
  /** Deponun tarayıcıda açılabilir adresi. */
  repositoryUrl?: string | null;
  /** Commit'in adresi. */
  commitUrl?: string | null;
  /** Dalın adresi. */
  branchUrl?: string | null;
  /** İlişkili pull request / merge request adresi. */
  pullRequestUrl?: string | null;
}

/** Bir görevin yaşam döngüsündeki durumu. Sayısal değerler kalıcıdır; değiştirilmemelidir. */
export type TaskRunStatus =
  | 'Pending'
  | 'Running'
  | 'Waiting'
  | 'BuildRunning'
  | 'TestsRunning'
  | 'Succeeded'
  | 'Failed'
  | 'Cancelled'
  | 'TimedOut';

/** Liste görünümleri için hafif görev temsili. */
export interface TaskRunSummaryResponse {
  /** Görev kimliği. */
  id: string;
  /** Başlık. */
  title: string;
  /** Görevin türü. İstatistik ve bildirim ikonu seçimi için kullanılır. */
  kind: TaskKind;
  /** Bir görevin yaşam döngüsündeki durumu. Sayısal değerler kalıcıdır; değiştirilmemelidir. */
  status: TaskRunStatus;
  /** Kanal bağımsız bildirim önceliği. Sağlayıcılar bunu kendi ölçeklerine çevirir. */
  priority: NotificationPriority;
  /** Proje. */
  project?: string | null;
  /** Dal. */
  branch?: string | null;
  /** Makine. */
  machineName?: string | null;
  /** Agent. */
  agentName?: string | null;
  /** Başlangıç. */
  startedAt: string;
  /** Bitiş. */
  completedAt?: string | null;
  /** Süre (ms). */
  durationMs?: number | null;
  /** Görev bitti mi. */
  isTerminal: boolean;
  /** Görev kullanıcı tarafından durdurulduğu için mi kapandı. */
  interruptedByUser: boolean;
  /** Hata mesajı. */
  errorMessage?: string | null;
}

/** Sayfalı sorgu sonucu. */
export interface TaskRunSummaryResponsePagedResult {
  /** Bu sayfadaki öğeler. */
  items: TaskRunSummaryResponse[];
  /** 1 tabanlı sayfa numarası. */
  page: number;
  /** Sayfa başına öğe sayısı. */
  pageSize: number;
  /** Filtreye uyan toplam öğe sayısı. */
  totalCount: number;
  /** Toplam sayfa sayısı. */
  totalPages: number;
  /** Sonraki sayfa var mı. */
  hasNextPage: boolean;
  /** Önceki sayfa var mı. */
  hasPreviousPage: boolean;
}

/** Tek durum geçişi. */
export interface TaskStatusHistoryResponse {
  /** Bir görevin yaşam döngüsündeki durumu. Sayısal değerler kalıcıdır; değiştirilmemelidir. */
  fromStatus: TaskRunStatus;
  /** Bir görevin yaşam döngüsündeki durumu. Sayısal değerler kalıcıdır; değiştirilmemelidir. */
  toStatus: TaskRunStatus;
  /** Not. */
  note?: string | null;
  /** Geçiş anı. */
  occurredAt: string;
  /** Önceki durumda geçen süre. */
  durationInPreviousStatusMs: number;
}

/** Bir kanalın canlı testini ister. */
export interface TestProviderRequest {
  /** Bildirimin gönderileceği kanal. Her değer bir `INotificationProvider` ile eşleşir. */
  channel: NotificationChannel;
  /** Gönderilecek deneme mesajı. */
  message?: string | null;
}

/** Sağlayıcı test sonucu. */
export interface TestProviderResponse {
  /** Bildirimin gönderileceği kanal. Her değer bir `INotificationProvider` ile eşleşir. */
  channel: NotificationChannel;
  /** Başarılı mı. */
  isSuccess: boolean;
  /** Hata açıklaması. */
  error?: string | null;
  /** Geçen süre. */
  elapsedMs: number;
}

/** Token tüketiminin gün ve hafta özeti. Bildirim metnine ve panele aynı kaynaktan gider. */
export interface TokenUsageSummary {
  /** Yerel takvim gününün başından beri. */
  today: TokenUsageTotals;
  /** Son 7 günün kayan penceresi. */
  lastSevenDays: TokenUsageTotals;
}

/** Bir zaman penceresindeki token tüketimi. */
export interface TokenUsageTotals {
  /** Girdi token toplamı. */
  inputTokens: number;
  /** Çıktı token toplamı. */
  outputTokens: number;
  /** Önbelleğe yazılan girdi token toplamı. */
  cacheCreationTokens: number;
  /** Önbellekten okunan girdi token toplamı. */
  cacheReadTokens: number;
  /** Toplama katkı veren görev sayısı. */
  taskCount: number;
  /** Pencerenin USD maliyeti. Fiyatı tanımlı olmayan modellerin tüketimi bu toplama girmez; AiTaskNotifier.Application.Contracts.Dashboard.TokenUsageTotals.UnpricedTaskCount kaç görevin dışarıda kaldığını söyler. */
  costUsd: number;
  /** Modeli bilinmediği için fiyatlanamayan görev sayısı. */
  unpricedTaskCount: number;
  /** Dört kalemin toplamı. */
  totalTokens: number;
}

/** Görevin bağlam ve sayaç alanlarını günceller. null alanlar dokunulmadan bırakılır. */
export interface UpdateTaskRunRequest {
  /** Yeni başlık. */
  title?: string | null;
  /** Yeni açıklama. */
  description?: string | null;
  /** Yeni tür. */
  kind?: TaskKind | null;
  /** Yeni öncelik. */
  priority?: NotificationPriority | null;
  /** Proje/depo adı. */
  project?: string | null;
  /** Git dalı. */
  branch?: string | null;
  /** Git commit SHA'sı. */
  commitSha?: string | null;
  /** Değişen dosya sayısı. */
  changedFileCount?: number | null;
  /** Geçen test sayısı. */
  testsPassed?: number | null;
  /** Toplam test sayısı. */
  testsTotal?: number | null;
  /** Girdi token sayısı. */
  inputTokens?: number | null;
  /** Çıktı token sayısı. */
  outputTokens?: number | null;
  /** Önbelleğe yazılan girdi token sayısı. */
  cacheCreationTokens?: number | null;
  /** Önbellekten okunan girdi token sayısı. */
  cacheReadTokens?: number | null;
  /** Tahmini maliyet. Verilmezse model ve token sayılarından hesaplanır. */
  costUsd?: number | null;
  /** Kullanılan AI modeli. Görev açıldıktan sonra da bildirilebilir. */
  aiModel?: string | null;
  /** Serbest biçimli ek veri. */
  metadata?: Record<string, string> | null;
  /** Sessizlik toleransı (dakika). */
  timeoutMinutes?: number | null;
}

/** Durum güncelleme isteği. Durum adı büyük/küçük harf ve ayırıcı toleranslı çözülür ("tests_running", "TestsRunning", "tests running" hepsi geçerlidir). */
export interface UpdateTaskStatusRequest {
  /** Hedef durum adı. */
  status: string;
  /** Geçişe iliştirilecek not; aynı zamanda log satırı olarak yazılır. */
  message?: string | null;
  /** Hata mesajı. */
  errorMessage?: string | null;
  /** Bildirim davranışı: true zorla gönder, false hiç gönderme, null varsayılan kural (yalnızca terminal durumlarda gönder). */
  notify?: boolean | null;
  /** Olayın gerçekleştiği an. Olayı biriktirip sonra yollayan istemciler verir; verilmezse isteğin geldiği an sayılır. */
  occurredAt?: string | null;
}

/** Kullanıcı güncelleme isteği. Verilmeyen alanlar değişmez. */
export interface UpdateUserRequest {
  /** Yeni görünen ad. */
  displayName?: string | null;
  /** Yeni rol. */
  role?: UserRole | null;
  /** Hesap etkin mi. */
  isActive?: boolean | null;
}

/** Yönetim ekranında listelenen kullanıcı. */
export interface UserResponse {
  /** Kullanıcı kimliği. */
  id: string;
  /** Giriş kimliği. */
  email: string;
  /** Panelde gösterilen ad. */
  displayName: string;
  /** Panel kullanıcısının rolü. Rol yalnızca kullanıcı yönetimine erişimi belirler; görev, anahtar ve bildirim verisi her iki rolde de yalnızca kendi sahibine görünür. */
  role: UserRole;
  /** Hesap giriş yapabilir durumda mı. */
  isActive: boolean;
  /** Son başarılı giriş anı (UTC). */
  lastLoginAt?: string | null;
  /** Kilit bitiş anı (UTC); kilit yoksa null. */
  lockedUntil?: string | null;
  /** Hesabın açılma anı (UTC). */
  createdAt: string;
}

/** Panel kullanıcısının rolü. Rol yalnızca kullanıcı yönetimine erişimi belirler; görev, anahtar ve bildirim verisi her iki rolde de yalnızca kendi sahibine görünür. */
export type UserRole =
  | 'Member'
  | 'Admin';
