import { useSyncExternalStore } from 'react';
import type {
  AuthStatus,
  BackupFile,
  BackupList,
  CurrentUser,
  DashboardStats,
  TaskAnalytics,
  PagedResponse,
  TaskRunSummary,
  TaskRunDetail,
  TaskLog,
  ApiKeyItem,
  ApiKeyCreatedResponse,
  ApiKeyScope,
  NotificationChannelConfig,
  NotificationChannelType,
  NotificationRecord,
  TestNotificationResponse,
  CreateTaskRunRequest,
  PanelUser,
  UserRole,
  SaveNotificationChannelRequest,
  SendNotificationRequest,
} from './types';

const STORAGE_KEY = 'atn_api_key';

export type AuthMode = 'api-key' | 'session';

let currentAuthMode: AuthMode = 'api-key';

/** Oturumlu kipte X-Api-Key başlığı gönderilmez; istekler yalnızca çerezle imzalanır. */
export function setAuthMode(mode: AuthMode): void {
  currentAuthMode = mode;
}

export function getAuthMode(): AuthMode {
  return currentAuthMode;
}

const apiKeyListeners = new Set<() => void>();

function notifyApiKeyChange(): void {
  for (const listener of apiKeyListeners) {
    listener();
  }
}

export function subscribeApiKey(listener: () => void): () => void {
  apiKeyListeners.add(listener);
  return () => {
    apiKeyListeners.delete(listener);
  };
}

/**
 * Geliştirme kolaylığı için otomatik kullanılacak anahtar. Değer `.env.local` dosyasından
 * gelir ve yalnızca `vite dev` derlemesine girer.
 *
 * Anahtar buraya sabit yazılmaz: istemci paketi herkese açıktır, gömülen anahtarı paneli
 * görebilen herkes okur. Üretim derlemesinde `import.meta.env.DEV` false olduğundan bu
 * dal tamamen elenir — panel anahtarsız açılır ve kullanıcıdan anahtar ister.
 */
export const DEV_API_KEY: string = import.meta.env.DEV
  ? (import.meta.env.VITE_ATN_DEV_API_KEY ?? '')
  : '';

export function getStoredApiKey(): string {
  return localStorage.getItem(STORAGE_KEY) || DEV_API_KEY;
}

/** Bileşenlerin saklı anahtar değiştiğinde kendiliğinden güncellenmesini sağlar. */
export function useStoredApiKey(): string {
  return useSyncExternalStore(subscribeApiKey, getStoredApiKey, () => '');
}

/** Panelin istek atabilmesi için bir anahtar var mı. */
export function hasApiKey(): boolean {
  return getStoredApiKey().length > 0;
}

export function setStoredApiKey(key: string): void {
  const trimmed = key.trim();
  if (!trimmed) {
    localStorage.removeItem(STORAGE_KEY);
  } else {
    localStorage.setItem(STORAGE_KEY, trimmed);
  }
  notifyApiKeyChange();
}

export class ApiError extends Error {
  status: number;
  detail?: string;

  constructor(status: number, message: string, detail?: string) {
    super(message);
    this.name = 'ApiError';
    this.status = status;
    this.detail = detail;
  }
}

// Yeniden denenmesi güvenli olan metotlar: aynı isteği tekrar atmak yan etki üretmez.
const IDEMPOTENT_METHODS = new Set(['GET', 'HEAD', 'PUT', 'DELETE']);

// Ağ/geçit katmanı hataları: istek sunucuya hiç ulaşmamış ya da bağlantı kopmuş olabilir.
// Dev ortamında Vite proxy, kopan keep-alive soketini 502 olarak raporluyor.
const RETRYABLE_STATUSES = new Set([502, 503, 504]);

const MAX_RETRIES = 2;

const delay = (ms: number) => new Promise((resolve) => setTimeout(resolve, ms));

/**
 * Oturum düştüğünde çağrılır. Oturum bilgisi React tarafında durduğu için istemci
 * onu doğrudan güncelleyemez; tek bir geri çağrı ile haber veriyoruz. Aksi hâlde çerez
 * süresi dolduğunda panel, sayfa yenilenene kadar boş tablolar gösterirdi.
 */
let unauthorizedHandler: (() => void) | null = null;

export function setUnauthorizedHandler(handler: (() => void) | null): void {
  unauthorizedHandler = handler;
}

// Oturum uç noktalarının kendi 401'i normaldir (yanlış parola, oturum yok); bunlar
// "oturumun düştü" sinyali sayılmaz, yoksa giriş ekranı kendi kendini tetiklerdi.
const SESSION_ENDPOINTS = [
  '/api/auth/login',
  '/api/auth/status',
  '/api/auth/me',
  '/api/auth/register',
  '/api/auth/forgot-password',
  '/api/auth/reset-password',
];

function shouldAttachApiKey(endpoint: string): boolean {
  if (endpoint.startsWith('/api/auth/')) {
    return false;
  }
  return currentAuthMode !== 'session';
}

async function parseErrorResponse(response: Response): Promise<{ message: string; detail?: string }> {
  let title = `HTTP Hata: ${response.status} ${response.statusText}`;
  let detailMessage: string | undefined;

  try {
    const errorData = (await response.json()) as {
      title?: string;
      detail?: string;
      errors?: Record<string, string[]>;
    };

    if (errorData.title) {
      title = errorData.title;
    }

    if (errorData.detail) {
      detailMessage = errorData.detail;
    } else if (errorData.errors && typeof errorData.errors === 'object') {
      const messages = Object.values(errorData.errors)
        .flat()
        .filter((item): item is string => typeof item === 'string' && item.trim().length > 0);
      if (messages.length > 0) {
        detailMessage = messages.join(' ');
      }
    }
  } catch {
    // ignore json parse error
  }

  if (RETRYABLE_STATUSES.has(response.status)) {
    title = 'Backend bağlantısı koptu';
    detailMessage =
      detailMessage ??
      `Dev proxy backend'e ulaşamadı (${response.status}). API'nin http://localhost:5130 üzerinde ` +
        'çalıştığını doğrulayın.';
  }

  // Kullanıcıya gösterilen message doğrudan en anlamlı açıklamayı taşısın (doğrulama ya da
  // iş kuralı ayrıntısı varsa genel başlık yerine onu göster).
  return { message: detailMessage || title, detail: detailMessage };
}

async function request<T>(
  endpoint: string,
  options: RequestInit = {},
  attempt: number = 0,
): Promise<T> {
  const apiKey = shouldAttachApiKey(endpoint) ? getStoredApiKey() : '';
  const headers: Record<string, string> = {
    'Content-Type': 'application/json',
    ...(options.headers as Record<string, string>),
  };

  if (apiKey) {
    headers['X-Api-Key'] = apiKey;
  }

  const method = (options.method ?? 'GET').toUpperCase();
  const canRetry = IDEMPOTENT_METHODS.has(method) && attempt < MAX_RETRIES && !options.signal?.aborted;

  let response: Response;
  try {
    response = await fetch(endpoint, {
      ...options,
      headers,
    });
  } catch (networkError) {
    if (options.signal?.aborted) {
      throw networkError;
    }
    if (canRetry) {
      await delay(250 * (attempt + 1));
      return request<T>(endpoint, options, attempt + 1);
    }
    throw new ApiError(
      0,
      'Sunucuya ulaşılamadı',
      `API (${method} ${endpoint}) yanıt vermedi. Backend çalışıyor mu kontrol edin. ` +
        `${(networkError as Error).message}`,
    );
  }

  if (RETRYABLE_STATUSES.has(response.status) && canRetry) {
    await delay(250 * (attempt + 1));
    return request<T>(endpoint, options, attempt + 1);
  }

  if (response.status === 401 && !SESSION_ENDPOINTS.includes(endpoint)) {
    unauthorizedHandler?.();
  }

  if (!response.ok) {
    const { message, detail } = await parseErrorResponse(response);
    throw new ApiError(response.status, message, detail);
  }

  if (response.status === 204) {
    return {} as T;
  }

  // /health gibi uç noktalar text/plain döner; JSON ayrıştırması patlamasın
  const contentType = response.headers.get('content-type') ?? '';
  if (!contentType.includes('application/json')) {
    return (await response.text()) as T;
  }

  return response.json();
}

export const api = {
  // Health
  checkHealth: () => request<string>('/health'),

  // Auth — oturum çerezi üzerinden çalışır, API anahtarı kullanmaz.
  getAuthStatus: () => request<AuthStatus>('/api/auth/status'),

  login: (email: string, password: string) =>
    request<CurrentUser>('/api/auth/login', {
      method: 'POST',
      body: JSON.stringify({ email, password }),
    }),

  register: (email: string, password: string, displayName?: string) =>
    request<CurrentUser>('/api/auth/register', {
      method: 'POST',
      body: JSON.stringify({ email, password, displayName }),
    }),

  forgotPassword: (email: string) =>
    request<void>('/api/auth/forgot-password', {
      method: 'POST',
      body: JSON.stringify({ email }),
    }),

  resetPassword: (token: string, newPassword: string) =>
    request<void>('/api/auth/reset-password', {
      method: 'POST',
      body: JSON.stringify({ token, newPassword }),
    }),

  logout: () => request<void>('/api/auth/logout', { method: 'POST' }),

  getCurrentUser: () => request<CurrentUser>('/api/auth/me'),

  changePassword: (currentPassword: string, newPassword: string) =>
    request<void>('/api/auth/change-password', {
      method: 'POST',
      body: JSON.stringify({ currentPassword, newPassword }),
    }),

  // Users — yalnızca yönetici rolü erişir, istekler oturum çereziyle gider.
  getUsers: () => request<PanelUser[]>('/api/users'),

  createUser: (data: { email: string; password: string; displayName?: string; role?: UserRole }) =>
    request<PanelUser>('/api/users', {
      method: 'POST',
      body: JSON.stringify(data),
    }),

  updateUser: (id: string, data: { displayName?: string; role?: UserRole; isActive?: boolean }) =>
    request<PanelUser>(`/api/users/${id}`, {
      method: 'PATCH',
      body: JSON.stringify(data),
    }),

  resetUserPassword: (id: string, newPassword: string) =>
    request<void>(`/api/users/${id}/password`, {
      method: 'POST',
      body: JSON.stringify({ newPassword }),
    }),

  // Dashboard
  getDashboardStats: (recent: number = 10) =>
    request<DashboardStats>(`/api/dashboard/stats?recent=${recent}`),

  getAnalytics: (days: number = 14) =>
    request<TaskAnalytics>(`/api/dashboard/analytics?days=${days}`),

  // Yedekler — yalnızca Admin yetkisi olan anahtar/oturum erişir.
  getBackups: () => request<BackupList>('/api/backups'),

  createBackup: () => request<BackupFile>('/api/backups', { method: 'POST' }),

  /**
   * Yedeği indirir. Anahtarlı kipte `X-Api-Key` başlığı gerekir; oturumlu kipte çerez
   * kendiliğinden gider ve boş anahtar başlığı gönderilmez.
   */
  downloadBackup: async (fileName: string) => {
    const endpoint = `/api/backups/${encodeURIComponent(fileName)}`;
    const apiKey = shouldAttachApiKey(endpoint) ? getStoredApiKey() : '';
    const headers: Record<string, string> = apiKey ? { 'X-Api-Key': apiKey } : {};

    const response = await fetch(endpoint, { headers });

    if (response.status === 401) {
      unauthorizedHandler?.();
    }

    if (!response.ok) {
      const { message, detail } = await parseErrorResponse(response);
      throw new ApiError(response.status, message || 'Yedek indirilemedi', detail);
    }

    return response.blob();
  },

  // Tasks
  getTasks: (
    params: {
      status?: string;
      kind?: string;
      project?: string;
      branch?: string;
      agentName?: string;
      onlyActive?: boolean;
      search?: string;
      page?: number;
      pageSize?: number;
    },
    signal?: AbortSignal,
  ) => {
    const query = new URLSearchParams();
    Object.entries(params).forEach(([key, val]) => {
      if (val !== undefined && val !== null && val !== '') {
        query.append(key, String(val));
      }
    });
    return request<PagedResponse<TaskRunSummary>>(`/api/tasks?${query.toString()}`, { signal });
  },

  getTaskDetail: (id: string) => request<TaskRunDetail>(`/api/tasks/${id}`),

  getTaskLogs: (id: string, limit: number = 500) =>
    request<TaskLog[]>(`/api/tasks/${id}/logs?limit=${limit}`),

  createTask: (data: CreateTaskRunRequest) =>
    request<TaskRunDetail>('/api/tasks', {
      method: 'POST',
      body: JSON.stringify(data),
    }),

  completeTask: (id: string, data: { success: boolean; summary?: string; errorMessage?: string }) =>
    request<TaskRunDetail>(`/api/tasks/${id}/complete`, {
      method: 'POST',
      body: JSON.stringify(data),
    }),

  cancelTask: (id: string, reason?: string) =>
    request<TaskRunDetail>(`/api/tasks/${id}/cancel`, {
      method: 'POST',
      body: JSON.stringify({ reason }),
    }),

  deleteTask: (id: string) =>
    request<void>(`/api/tasks/${id}`, {
      method: 'DELETE',
    }),

  // Api Keys
  getApiKeys: () => request<ApiKeyItem[]>('/api/api-keys'),

  createApiKey: (name: string, scopes: ApiKeyScope = 'Agent') =>
    request<ApiKeyCreatedResponse>('/api/api-keys', {
      method: 'POST',
      body: JSON.stringify({ name, scopes }),
    }),

  revokeApiKey: (id: string) =>
    request<void>(`/api/api-keys/${id}`, {
      method: 'DELETE',
    }),

  // Notifications
  getNotificationHistory: (page: number = 1, pageSize: number = 25) =>
    request<PagedResponse<NotificationRecord>>(`/api/notifications?page=${page}&pageSize=${pageSize}`),

  deleteNotification: (id: string) =>
    request<void>(`/api/notifications/${id}`, {
      method: 'DELETE',
    }),

  clearNotificationHistory: () =>
    request<{ deletedCount: number }>('/api/notifications', {
      method: 'DELETE',
    }),

  getNotificationChannels: () => request<NotificationChannelConfig[]>('/api/notifications/channels'),

  createNotificationChannel: (payload: SaveNotificationChannelRequest) =>
    request<NotificationChannelConfig>('/api/notifications/channels', {
      method: 'POST',
      body: JSON.stringify(payload),
    }),

  updateNotificationChannel: (id: string, payload: SaveNotificationChannelRequest) =>
    request<NotificationChannelConfig>(`/api/notifications/channels/${id}`, {
      method: 'PUT',
      body: JSON.stringify(payload),
    }),

  deleteNotificationChannel: (id: string) =>
    request<void>(`/api/notifications/channels/${id}`, {
      method: 'DELETE',
    }),

  // Settings gönderilmez: backend yalnızca dolu gelirse birleştirir, boşken mevcut
  // ayarları (ntfy topic dâhil) olduğu gibi korur.
  setNotificationChannelEnabled: (channel: NotificationChannelConfig, isEnabled: boolean) =>
    request<NotificationChannelConfig>(`/api/notifications/channels/${channel.id}`, {
      method: 'PUT',
      body: JSON.stringify({
        channel: channel.channel,
        name: channel.name,
        isEnabled,
        triggerStatuses: channel.triggerStatuses,
        minimumPriority: channel.minimumPriority,
      }),
    }),

  testNotificationChannel: (channel: NotificationChannelType, message?: string) =>
    request<TestNotificationResponse>('/api/notifications/test', {
      method: 'POST',
      body: JSON.stringify({ channel, message }),
    }),

  testDevice: (id: string) =>
    request<TestNotificationResponse>(`/api/devices/${id}/test`, { method: 'POST' }),

  sendNotification: (data: SendNotificationRequest) =>
    request<NotificationRecord[]>('/api/notifications', {
      method: 'POST',
      body: JSON.stringify(data),
    }),
};
