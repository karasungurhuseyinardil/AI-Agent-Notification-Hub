import React, { useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Download, HardDrive, Loader2, ShieldAlert } from 'lucide-react';
import { api, ApiError } from '@/lib/api-client';
import { formatRelativeTime } from '@/lib/utils';

/** Bayt değerini kısa ve okunur yazar; yedek boyutları KB ile GB arasında geziniyor. */
function formatSize(bytes: number): string {
  if (bytes >= 1_073_741_824) return `${(bytes / 1_073_741_824).toFixed(1)} GB`;
  if (bytes >= 1_048_576) return `${(bytes / 1_048_576).toFixed(1)} MB`;
  if (bytes >= 1024) return `${(bytes / 1024).toFixed(0)} KB`;
  return `${bytes} B`;
}

/**
 * Veritabanı yedekleri: liste, elle yedek alma, indirme.
 *
 * Uç noktalar `Admin` yetkisi ister — yedek dosyası veritabanının tamamıdır. Yetkisiz
 * anahtarla açılan panelde kutu hata yerine kısa bir açıklama gösterir.
 */
export const BackupCard: React.FC = () => {
  const queryClient = useQueryClient();
  const [message, setMessage] = useState<string | null>(null);

  const { data, isLoading, error } = useQuery({
    queryKey: ['backups'],
    queryFn: () => api.getBackups(),
    retry: false,
  });

  const create = useMutation({
    mutationFn: () => api.createBackup(),
    onSuccess: (backup) => {
      setMessage(`Yedek alındı: ${backup.fileName}`);
      queryClient.invalidateQueries({ queryKey: ['backups'] });
    },
    onError: (mutationError: Error) => setMessage(mutationError.message),
  });

  const download = async (fileName: string) => {
    try {
      const blob = await api.downloadBackup(fileName);
      const url = URL.createObjectURL(blob);
      const link = document.createElement('a');

      link.href = url;
      link.download = fileName;
      document.body.appendChild(link);
      link.click();
      link.remove();

      // Firefox/Safari indirme akışını başlatmadan nesne adresini iptal etmesin.
      setTimeout(() => URL.revokeObjectURL(url), 1000);
    } catch (downloadError) {
      setMessage((downloadError as Error).message);
    }
  };

  const status = error as ApiError | null;
  const forbidden = status?.status === 403 || status?.status === 401;

  return (
    <div className="p-6 rounded-2xl glass-panel space-y-4">
      <div className="flex items-center justify-between gap-3">
        <div className="flex items-center gap-3">
          <div className="p-2.5 rounded-xl bg-emerald-500/10 text-emerald-400 border border-emerald-500/20">
            <HardDrive className="w-5 h-5" />
          </div>
          <div>
            <h3 className="text-sm font-bold text-white">Veritabanı Yedekleri</h3>
            <p className="text-xs text-slate-400">Günlük otomatik yedek; son 7 dosya saklanır</p>
          </div>
        </div>

        {data?.isSupported && (
          <button
            onClick={() => create.mutate()}
            disabled={create.isPending}
            className="flex items-center gap-2 px-3 py-2 rounded-xl bg-emerald-600 hover:bg-emerald-500 text-white text-xs font-semibold transition-colors disabled:opacity-50"
          >
            {create.isPending ? <Loader2 className="w-3.5 h-3.5 animate-spin" /> : <HardDrive className="w-3.5 h-3.5" />}
            {create.isPending ? 'Alınıyor...' : 'Şimdi yedek al'}
          </button>
        )}
      </div>

      {forbidden ? (
        <p className="text-xs text-slate-400 flex items-start gap-2">
          <ShieldAlert className="w-4 h-4 text-amber-400 shrink-0 mt-0.5" />
          Yedekleri görmek için yönetici yetkisi gerekiyor — yedek dosyası veritabanının
          tamamıdır (denetim kaydı ve anahtar özetleri dâhil).
        </p>
      ) : error ? (
        <p className="text-xs text-red-400">
          Yedek listesi alınamadı: {(error as Error).message}
        </p>
      ) : isLoading ? (
        <p className="text-xs text-slate-500">Yükleniyor...</p>
      ) : data && !data.isSupported ? (
        <p className="text-xs text-slate-400">
          Bu kurulum PostgreSQL kullanıyor; yedek uygulama içinden alınamaz. Anlık görüntü
          sağlayıcının işidir (Supabase → Database → Backups ya da <code>pg_dump</code>).
        </p>
      ) : (
        <>
          <p className="text-[11px] text-slate-500 font-mono break-all">{data?.directory}</p>

          {data && data.items.length > 0 ? (
            <div className="space-y-1.5">
              {data.items.map((backup) => (
                <div
                  key={backup.fileName}
                  className="flex items-center justify-between gap-3 px-3 py-2 rounded-xl bg-slate-900/60 border border-slate-800 text-xs"
                >
                  <span className="font-mono text-slate-200 truncate">{backup.fileName}</span>
                  <span className="text-slate-400 whitespace-nowrap">
                    {formatSize(backup.sizeBytes)} · {formatRelativeTime(backup.createdAt)}
                  </span>
                  <button
                    onClick={() => download(backup.fileName)}
                    className="p-1.5 rounded-lg bg-slate-800 text-slate-300 hover:text-white transition-colors shrink-0"
                    title="İndir"
                  >
                    <Download className="w-3.5 h-3.5" />
                  </button>
                </div>
              ))}
            </div>
          ) : (
            <p className="text-xs text-slate-500">Henüz yedek yok.</p>
          )}
        </>
      )}

      {message && (
        <div className="flex items-center justify-between gap-2 text-[11px] text-slate-300 bg-slate-900/70 border border-slate-700 rounded-xl px-3 py-2">
          <span className="truncate">{message}</span>
          <button onClick={() => setMessage(null)} className="text-slate-400 hover:text-white shrink-0">
            Kapat
          </button>
        </div>
      )}
    </div>
  );
};
