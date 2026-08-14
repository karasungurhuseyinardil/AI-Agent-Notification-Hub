// Uygulamanın kullandığı tip adları. Gövdeler backend sözleşmesinden üretilir
// (`api-schema.ts`, `npm run api:types`); burada yalnızca kısa takma adlar durur.
//
// Bu dosyada elle alan tanımlamayın. Backend'de bir alan yeniden adlandırıldığında
// üretilen tipten düşer, `tsc -b` onu kullanan her satırı hata olarak gösterir —
// panelin sessizce boş sütun göstermesi böyle engellenir.

import type {
  ApiKeyResponse,
  AuthStatusResponse,
  BackupListResponse,
  CreatedApiKeyResponse,
  CurrentUserResponse,
  DashboardStatsResponse,
  TaskAnalyticsResponse,
  NotificationChannel,
  NotificationChannelResponse,
  NotificationResponse,
  TaskLogResponse,
  TaskRunDetailResponse,
  TaskRunSummaryResponse,
  TaskRunSummaryResponsePagedResult,
  TaskStatusHistoryResponse,
  TestProviderResponse,
  UserResponse,
} from './api-schema';

// Dikkat: `ApiKeyScope` bir [Flags] enum'u. Birden çok yetki tek metinde virgülle
// birleşerek gelir ("TaskRead, TaskWrite"). OpenAPI bunu tarif edemediği için üretilen
// tip tek bir değer gibi görünür — okurken metin muamelesi yapın, eşitlik karşılaştırmayın.
export type {
  ApiKeyScope,
  BackupFile,
  CreateTaskRunRequest,
  DailyTaskTrendPoint,
  ErrorGroup,
  UserRole,
  NotificationDeliveryStatus,
  NotificationHealth,
  NotificationPriority,
  SaveNotificationChannelRequest,
  SendNotificationRequest,
  TaskKind,
  TaskLogLevel,
  TaskRunStatus,
  TokenUsageSummary,
  TokenUsageTotals,
} from './api-schema';

export type AuthStatus = AuthStatusResponse;
export type CurrentUser = CurrentUserResponse;
export type TaskRunSummary = TaskRunSummaryResponse;
export type TaskRunDetail = TaskRunDetailResponse;
export type TaskStatusHistory = TaskStatusHistoryResponse;
export type TaskLog = TaskLogResponse;
export type DashboardStats = DashboardStatsResponse;
export type TaskAnalytics = TaskAnalyticsResponse;
export type BackupList = BackupListResponse;
export type ApiKeyItem = ApiKeyResponse;
export type ApiKeyCreatedResponse = CreatedApiKeyResponse;
export type NotificationChannelConfig = NotificationChannelResponse;
export type NotificationChannelType = NotificationChannel;
export type NotificationRecord = NotificationResponse;
export type TestNotificationResponse = TestProviderResponse;
export type PanelUser = UserResponse;

// Sayfalama zarfı backend'de her öğe tipi için ayrı bir şema olarak açılıyor
// (`TaskRunSummaryResponsePagedResult`, `NotificationResponsePagedResult`, ...).
// Sayfa alanları hepsinde aynı olduğundan tek generic tip olarak kullanıyoruz;
// zarf alanları yine üretilen şemadan geliyor.
export type PagedResponse<T> = Omit<TaskRunSummaryResponsePagedResult, 'items'> & {
  items: T[];
};
