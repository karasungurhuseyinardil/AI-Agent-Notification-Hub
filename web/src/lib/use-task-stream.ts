import { useEffect, useRef, useState } from 'react';
import { useQueryClient } from '@tanstack/react-query';
import { useStoredApiKey } from './api-client';
import { useAuth } from './use-auth';

/** Sunucudan gelen tek olay. Alan adları backend'deki TaskEvent ile birebir. */
export interface TaskStreamEvent {
  type: 'created' | 'updated' | 'deleted';
  taskRunId: string;
  at: string;
}

/**
 * Yeniden bağlanma gecikmeleri (ms). Backend yeniden başlarken panel saniyede bir istek
 * atmasın; art arda kopuşta bekleme uzuyor, başarılı bağlantıda baştan başlıyor.
 */
const RETRY_DELAYS = [1000, 2000, 5000, 10000, 30000];

/** Bir görev değiştiğinde tazelenecek sorgular. */
const AFFECTED_QUERY_KEYS = [
  ['dashboard-stats'],
  ['dashboard-analytics'],
  ['tasks-list'],
  ['notification-history'],
];

/**
 * Görev değişikliklerini SSE ile dinler ve ilgili React Query önbelleklerini tazeler.
 *
 * `EventSource` kullanılmıyor: o API isteğe özel başlık koyamıyor, panel ise kimliğini
 * `X-Api-Key` başlığıyla taşıyor. Anahtarı sorgu dizesine koymak, onu vekil ve sunucu
 * günlüklerine yazdırmak demekti — bunun yerine akış `fetch` ile okunuyor.
 *
 * @returns Bağlantının canlı olup olmadığı. Panel buna bakıp yoklama aralığını kapatıyor.
 */
export function useTaskStream(): { isLive: boolean } {
  const queryClient = useQueryClient();
  const { loginRequired, user, onUnauthorized } = useAuth();
  const storedApiKey = useStoredApiKey();
  const [isLive, setIsLive] = useState(false);

  const canConnect = loginRequired ? Boolean(user) : Boolean(storedApiKey);
  const effectiveApiKey = loginRequired ? '' : storedApiKey;

  // Etkin bağlantı ve zamanlayıcı efektin dışında tutuluyor: React 19'un çift çalıştırdığı
  // geliştirme kipinde iki akış birden açılmasın.
  const abortRef = useRef<AbortController | null>(null);

  useEffect(() => {
    if (!canConnect) {
      setIsLive(false);
      return;
    }

    let stopped = false;
    let attempt = 0;
    let retryTimer: ReturnType<typeof setTimeout> | undefined;

    const invalidate = () => {
      for (const key of AFFECTED_QUERY_KEYS) {
        queryClient.invalidateQueries({ queryKey: key });
      }
    };

    const scheduleRetry = () => {
      if (stopped) return;

      const delay = RETRY_DELAYS[Math.min(attempt, RETRY_DELAYS.length - 1)];
      attempt += 1;
      retryTimer = setTimeout(connect, delay);
    };

    const connect = async () => {
      if (stopped) return;

      const controller = new AbortController();
      abortRef.current = controller;

      try {
        const response = await fetch('/api/tasks/stream', {
          headers: effectiveApiKey ? { 'X-Api-Key': effectiveApiKey } : {},
          signal: controller.signal,
        });

        if (response.status === 401) {
          setIsLive(false);
          if (loginRequired) {
            onUnauthorized();
          }
          return;
        }

        if (!response.ok || !response.body) {
          setIsLive(false);
          scheduleRetry();
          return;
        }

        setIsLive(true);
        attempt = 0;

        const reader = response.body.getReader();
        const decoder = new TextDecoder();
        let buffer = '';

        for (;;) {
          const { done, value } = await reader.read();
          if (done) break;

          buffer += decoder.decode(value, { stream: true });

          // SSE çerçeveleri boş satırla ayrılır. Son parça yarım kalmış olabilir,
          // tamponda bırakılıp bir sonraki okumayla tamamlanıyor.
          const frames = buffer.split('\n\n');
          buffer = frames.pop() ?? '';

          for (const frame of frames) {
            const line = frame.split('\n').find((item) => item.startsWith('data:'));
            if (!line) continue; // kalp atışı (": ping") — bağlantı canlı, veri yok

            try {
              const event = JSON.parse(line.slice(5).trim()) as TaskStreamEvent;

              // Görev ayrıntısı açıksa o da tazelenmeli.
              queryClient.invalidateQueries({ queryKey: ['task-detail', event.taskRunId] });
              queryClient.invalidateQueries({ queryKey: ['task-logs', event.taskRunId] });
              invalidate();
            } catch {
              // Bozuk çerçeve akışı düşürmemeli; bir sonraki olay yine gelir.
            }
          }
        }

        setIsLive(false);
        scheduleRetry();
      } catch {
        // İptal edilen istek de buraya düşer; kapanışta yeniden bağlanmayı stopped engelliyor.
        setIsLive(false);
        scheduleRetry();
      }
    };

    connect();

    return () => {
      stopped = true;
      clearTimeout(retryTimer);
      abortRef.current?.abort();
      setIsLive(false);
    };
  }, [queryClient, canConnect, effectiveApiKey, loginRequired, onUnauthorized]);

  return { isLive };
}
