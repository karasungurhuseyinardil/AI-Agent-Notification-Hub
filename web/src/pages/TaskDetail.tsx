import React, { useState } from 'react';
import { useParams, Link, useNavigate } from 'react-router-dom';
import { useQuery, useQueryClient } from '@tanstack/react-query';
import { api, ApiError } from '@/lib/api-client';
import { StatusBadge } from '@/components/shared/StatusBadge';
import { formatDuration, formatDate, formatTime, formatTokens, formatCurrency } from '@/lib/utils';
import { useTaskStreamStatus } from '@/lib/use-task-stream-status';
import {
  ArrowLeft,
  CheckCircle2,
  XCircle,
  AlertTriangle,
  RefreshCw,
  Ban,
  ExternalLink,
  Trash2
} from 'lucide-react';

export const TaskDetail: React.FC = () => {
  const { id } = useParams<{ id: string }>();
  const navigate = useNavigate();
  const queryClient = useQueryClient();
  const [activeTab, setActiveTab] = useState<'details' | 'timeline' | 'logs'>('details');
  const [confirmDelete, setConfirmDelete] = useState(false);
  const [isDeleting, setIsDeleting] = useState(false);

  const { isLive } = useTaskStreamStatus();

  // Akış açıkken durum değişikliğini sunucu duyuruyor; yoklama seyrek bir emniyet
  // kemerine iniyor. Log satırları akışta taşınmıyor (olay yalnızca görev değişimini
  // bildiriyor), bu yüzden log sekmesi açıkken yoklama sıkı kalıyor.
  const { data: task, isLoading, isError, refetch } = useQuery({
    queryKey: ['task-detail', id],
    queryFn: () => api.getTaskDetail(id!),
    enabled: !!id,
    refetchInterval: (query) =>
      query.state.data?.isTerminal ? false : isLive ? 30000 : 5000,
  });

  const { data: logs } = useQuery({
    queryKey: ['task-logs', id],
    queryFn: () => api.getTaskLogs(id!),
    enabled: !!id && activeTab === 'logs',
    refetchInterval: () => (task?.isTerminal ? false : 4000),
  });

  const handleComplete = async (success: boolean) => {
    if (!id) return;
    try {
      await api.completeTask(id, {
        success,
        summary: success ? 'Dashboard üzerinden tamamlandı' : 'Dashboard üzerinden başarısız işaretlendi',
      });
      refetch();
    } catch (err: any) {
      alert(`Hata: ${err.message}`);
    }
  };

  const handleCancel = async () => {
    if (!id) return;
    try {
      await api.cancelTask(id, 'Dashboard üzerinden iptal edildi');
      refetch();
    } catch (err: any) {
      alert(`Hata: ${err.message}`);
    }
  };

  // Görevle birlikte log, durum geçmişi ve bildirim kayıtları da gider.
  const invalidateAfterDelete = () => {
    queryClient.invalidateQueries({ queryKey: ['tasks-list'] });
    queryClient.invalidateQueries({ queryKey: ['dashboard-stats'] });
    queryClient.invalidateQueries({ queryKey: ['dashboard-analytics'] });
    queryClient.invalidateQueries({ queryKey: ['notification-history'] });
  };

  const handleDelete = async () => {
    if (!id) return;
    setIsDeleting(true);
    try {
      await api.deleteTask(id);
      // Kayıt artık yok; detay sayfasında kalmak 404 verir.
      invalidateAfterDelete();
      navigate('/tasks');
    } catch (err: any) {
      // Kayıt zaten silinmişse hedefe ulaşılmış demektir.
      if (err instanceof ApiError && err.status === 404) {
        invalidateAfterDelete();
        navigate('/tasks');
        return;
      }
      setIsDeleting(false);
      setConfirmDelete(false);
      const detail = err instanceof ApiError && err.detail ? `\n${err.detail}` : '';
      alert(`Silinemedi: ${err.message}${detail}`);
    }
  };

  if (isLoading) {
    return (
      <div className="py-24 flex flex-col justify-center items-center gap-3 text-slate-400">
        <RefreshCw className="w-8 h-8 animate-spin text-blue-500" />
        <p className="text-xs font-medium">Görev detayları yükleniyor...</p>
      </div>
    );
  }

  if (isError || !task) {
    return (
      <div className="p-8 rounded-2xl glass-panel text-center space-y-4 max-w-md mx-auto mt-12">
        <AlertTriangle className="w-12 h-12 text-amber-400 mx-auto" />
        <h3 className="text-base font-bold text-white">Görev Bulunamadı</h3>
        <button
          onClick={() => navigate('/tasks')}
          className="px-4 py-2 rounded-xl bg-slate-800 hover:bg-slate-700 text-xs font-semibold text-white"
        >
          Görev Listesine Dön
        </button>
      </div>
    );
  }

  return (
    <div className="space-y-6 animate-in fade-in duration-300">
      {/* Top Back Link */}
      <Link
        to="/tasks"
        className="inline-flex items-center gap-2 text-xs font-medium text-slate-400 hover:text-white transition-colors"
      >
        <ArrowLeft className="w-4 h-4" />
        Görev Listesine Dön
      </Link>

      {/* Main Detail Header Card */}
      <div className="p-6 rounded-2xl glass-panel space-y-6">
        <div className="flex flex-col md:flex-row md:items-center justify-between gap-4">
          <div className="space-y-1">
            <div className="flex items-center gap-3 flex-wrap">
              <span className="px-2.5 py-0.5 rounded-full bg-slate-800 border border-slate-700 text-xs font-semibold text-slate-300">
                {task.kind}
              </span>
              <StatusBadge status={task.status} interrupted={task.interruptedByUser} />
              {task.project && (
                <span className="text-xs text-slate-400 font-mono">
                  {task.project} / {task.branch || 'main'}
                </span>
              )}
            </div>
            <h1 className="text-2xl font-black text-white tracking-tight pt-1">{task.title}</h1>
            {task.description && <p className="text-xs text-slate-400">{task.description}</p>}
            {task.summary && (
              <p className="text-xs text-emerald-300/90 pt-1">
                <span className="font-semibold text-emerald-400">Özet:</span> {task.summary}
              </p>
            )}
          </div>

          <div className="flex items-center gap-2">
            {/* Sonlandırma işlemleri yalnızca hâlâ çalışan görevlerde anlamlı */}
            {!task.isTerminal && (
              <>
                <button
                  onClick={() => handleComplete(true)}
                  className="flex items-center gap-1.5 px-3.5 py-2 rounded-xl bg-emerald-600 hover:bg-emerald-500 text-white text-xs font-semibold shadow-lg shadow-emerald-600/25 transition-all"
                >
                  <CheckCircle2 className="w-4 h-4" /> Tamamlandı Yap
                </button>
                <button
                  onClick={() => handleComplete(false)}
                  className="flex items-center gap-1.5 px-3.5 py-2 rounded-xl bg-red-600 hover:bg-red-500 text-white text-xs font-semibold shadow-lg shadow-red-600/25 transition-all"
                >
                  <XCircle className="w-4 h-4" /> Hatalı Yap
                </button>
                <button
                  onClick={handleCancel}
                  className="p-2 rounded-xl glass-card text-slate-400 hover:text-white transition-colors"
                  title="Görevi Durdur"
                >
                  <Ban className="w-4 h-4" />
                </button>
              </>
            )}
            <button
              onClick={() => setConfirmDelete(true)}
              className="p-2 rounded-xl glass-card text-slate-400 hover:text-red-400 transition-colors"
              title="Görevi Sil"
            >
              <Trash2 className="w-4 h-4" />
            </button>
          </div>
        </div>

        {/* Quick Stats Banner */}
        <div className="grid grid-cols-2 sm:grid-cols-4 gap-4 p-4 rounded-xl bg-slate-900/60 border border-slate-800 text-xs">
          <div>
            <span className="text-slate-400 block text-[11px]">Süre</span>
            <span className="font-mono font-bold text-white text-sm">{formatDuration(task.durationMs)}</span>
          </div>
          <div>
            <span className="text-slate-400 block text-[11px]">Agent / Model</span>
            <span className="font-mono text-slate-200 truncate block">
              {task.agentName || 'Agent'} ({task.aiModel || '-'})
            </span>
          </div>
          <div>
            <span className="text-slate-400 block text-[11px]">Değişen Dosya</span>
            <span className="font-mono text-slate-200">{task.changedFileCount ?? '-'} dosya</span>
          </div>
          <div>
            <span className="text-slate-400 block text-[11px]">Test Geçişi</span>
            <span className="font-mono text-emerald-400 font-bold">
              {task.testsPassed != null && task.testsTotal != null
                ? `${task.testsPassed}/${task.testsTotal}`
                : '-'}
            </span>
          </div>
        </div>

        {task.errorMessage && (
          <div className="p-3.5 rounded-xl bg-red-950/30 border border-red-500/25 text-xs space-y-1">
            <span className="font-semibold text-red-400 block">Hata Mesajı</span>
            <p className="font-mono text-red-200 whitespace-pre-wrap break-words">{task.errorMessage}</p>
          </div>
        )}
      </div>

      {/* Navigation Tabs */}
      <div className="flex border-b border-white/10 text-xs font-semibold gap-6">
        <button
          onClick={() => setActiveTab('details')}
          className={`pb-3 transition-all relative ${
            activeTab === 'details' ? 'text-blue-400 border-b-2 border-blue-500' : 'text-slate-400 hover:text-slate-200'
          }`}
        >
          Genel Detaylar
        </button>
        <button
          onClick={() => setActiveTab('timeline')}
          className={`pb-3 transition-all relative ${
            activeTab === 'timeline' ? 'text-blue-400 border-b-2 border-blue-500' : 'text-slate-400 hover:text-slate-200'
          }`}
        >
          Durum Zaman Çizelgesi ({task.statusHistory?.length || 0})
        </button>
        <button
          onClick={() => setActiveTab('logs')}
          className={`pb-3 transition-all relative ${
            activeTab === 'logs' ? 'text-blue-400 border-b-2 border-blue-500' : 'text-slate-400 hover:text-slate-200'
          }`}
        >
          Log Kayıtları
        </button>
      </div>

      {/* Tab 1: Details */}
      {activeTab === 'details' && (
        <div className="grid grid-cols-1 md:grid-cols-2 gap-6">
          <div className="p-6 rounded-2xl glass-panel space-y-4 text-xs">
            <h3 className="font-bold text-white text-sm">Bağlam & Makine Bilgisi</h3>
            <div className="space-y-3 divide-y divide-white/5">
              <div className="flex justify-between py-2">
                <span className="text-slate-400">Proje:</span>
                <span className="font-mono text-white">{task.project || '-'}</span>
              </div>
              <div className="flex justify-between py-2">
                <span className="text-slate-400">Dal (Branch):</span>
                <RepoLink url={task.branchUrl} text={task.branch} className="text-white" />
              </div>
              <div className="flex justify-between py-2">
                <span className="text-slate-400">Commit SHA:</span>
                <RepoLink
                  url={task.commitUrl}
                  text={task.commitSha?.slice(0, 10)}
                  className="text-blue-400"
                />
              </div>
              {task.pullRequestUrl && (
                <div className="flex justify-between py-2">
                  <span className="text-slate-400">Pull request:</span>
                  <a
                    href={task.pullRequestUrl}
                    target="_blank"
                    rel="noreferrer"
                    className="font-mono text-blue-400 hover:text-blue-300 underline inline-flex items-center gap-1"
                  >
                    #{task.pullRequestUrl.split('/').pop()}
                    <ExternalLink className="w-3 h-3" />
                  </a>
                </div>
              )}
              <div className="flex justify-between py-2">
                <span className="text-slate-400">Çalışan Makine:</span>
                <span className="font-mono text-white">{task.machineName || '-'}</span>
              </div>
              <div className="flex justify-between py-2">
                <span className="text-slate-400">Başlangıç Tarihi:</span>
                <span className="text-slate-200">{formatDate(task.startedAt)}</span>
              </div>
              <div className="flex justify-between py-2">
                <span className="text-slate-400">Bitiş Tarihi:</span>
                <span className="text-slate-200">{formatDate(task.completedAt)}</span>
              </div>
            </div>
          </div>

          <div className="p-6 rounded-2xl glass-panel space-y-4 text-xs">
            <h3 className="font-bold text-white text-sm">Token & Maliyet Analizi</h3>
            <div className="space-y-3 divide-y divide-white/5">
              <div className="flex justify-between py-2">
                <span className="text-slate-400">Prompt / Şablon:</span>
                <span className="font-mono text-white">{task.promptName || '-'}</span>
              </div>
              <div className="flex justify-between py-2">
                <span className="text-slate-400">Girdi Token (Input):</span>
                <span className="font-mono text-slate-200">{formatTokens(task.inputTokens)}</span>
              </div>
              <div className="flex justify-between py-2">
                <span className="text-slate-400">Çıktı Token (Output):</span>
                <span className="font-mono text-slate-200">{formatTokens(task.outputTokens)}</span>
              </div>
              {/* Claude Code'da hacmin büyük kısmı önbellek kalemlerinde: yalnızca
                  girdi/çıktı gösterilirse tüketim olduğundan küçük görünür. */}
              <div className="flex justify-between py-2">
                <span className="text-slate-400">Önbelleğe Yazılan:</span>
                <span className="font-mono text-slate-200">{formatTokens(task.cacheCreationTokens)}</span>
              </div>
              <div className="flex justify-between py-2">
                <span className="text-slate-400">Önbellekten Okunan:</span>
                <span className="font-mono text-slate-200">{formatTokens(task.cacheReadTokens)}</span>
              </div>
              <div className="flex justify-between py-2">
                <span className="text-slate-400">Toplam Token:</span>
                <span className="font-mono font-bold text-cyan-400">{formatTokens(task.totalTokens)}</span>
              </div>
              <div className="flex justify-between py-2">
                <span className="text-slate-400">Tahmini Maliyet (USD):</span>
                <span className="font-mono font-bold text-emerald-400">{formatCurrency(task.costUsd)}</span>
              </div>
              {task.errorFile && (
                <div className="pt-2">
                  <span className="text-red-400 font-semibold block mb-1">Hata Konumu:</span>
                  <p className="p-2.5 rounded-xl bg-red-950/30 border border-red-500/20 font-mono text-red-300">
                    {task.errorLine != null ? `${task.errorFile}:${task.errorLine}` : task.errorFile}
                  </p>
                </div>
              )}
            </div>
          </div>
        </div>
      )}

      {/* Tab 2: Timeline */}
      {activeTab === 'timeline' && (
        <div className="p-6 rounded-2xl glass-panel space-y-6">
          <h3 className="font-bold text-white text-sm">Durum Geçişleri</h3>
          <div className="relative pl-6 border-l-2 border-slate-800 space-y-6">
            {task.statusHistory.map((item, index) => (
              <div key={index} className="relative group">
                <div className="absolute -left-[31px] top-0.5 w-3.5 h-3.5 rounded-full bg-blue-500 border-4 border-slate-900" />
                <div className="space-y-1">
                  <div className="flex items-center gap-3">
                    <StatusBadge status={item.toStatus} />
                    <span className="text-xs text-slate-400">{formatDate(item.occurredAt)}</span>
                    {item.durationInPreviousStatusMs > 0 && (
                      <span className="text-[11px] text-slate-500 font-mono">
                        (önceki durumda: {formatDuration(item.durationInPreviousStatusMs)})
                      </span>
                    )}
                  </div>
                  {item.note && <p className="text-xs text-slate-300 font-mono pt-1">{item.note}</p>}
                </div>
              </div>
            ))}
          </div>
        </div>
      )}

      {/* Tab 3: Logs */}
      {activeTab === 'logs' && (
        <div className="p-6 rounded-2xl glass-panel space-y-4">
          <div className="flex items-center justify-between">
            <h3 className="font-bold text-white text-sm">Görev Log Konsolu</h3>
            <span className="text-xs text-slate-500">Son {logs?.length || 0} satır</span>
          </div>

          <div className="p-4 rounded-xl bg-black/80 border border-slate-800 font-mono text-xs text-slate-300 max-h-[500px] overflow-y-auto space-y-1.5">
            {logs && logs.length > 0 ? (
              logs.map((log) => (
                <div key={log.id} className="flex items-start gap-3 hover:bg-slate-900/60 p-1 rounded">
                  <span className="text-slate-500 shrink-0 select-none">
                    {formatTime(log.createdAt)}
                  </span>
                  <span
                    className={`font-semibold shrink-0 uppercase text-[10px] px-1.5 py-0.5 rounded ${
                      log.level === 'Error'
                        ? 'bg-red-500/20 text-red-400'
                        : log.level === 'Warning'
                        ? 'bg-amber-500/20 text-amber-400'
                        : 'bg-blue-500/20 text-blue-400'
                    }`}
                  >
                    {log.level}
                  </span>
                  <span className="text-slate-200 break-all">{log.message}</span>
                </div>
              ))
            ) : (
              <p className="text-slate-500 text-center py-6">Kayıtlı log satırı bulunmuyor.</p>
            )}
          </div>
        </div>
      )}

      {confirmDelete && (
        <div className="fixed inset-0 z-50 flex items-center justify-center p-4 bg-black/70 backdrop-blur-sm">
          <div className="relative w-full max-w-md p-6 glass-panel rounded-2xl border border-red-500/20 shadow-2xl space-y-4">
            <div className="flex items-start gap-3">
              <div className="p-2.5 rounded-xl bg-red-500/10 text-red-400 border border-red-500/20 shrink-0">
                <AlertTriangle className="w-5 h-5" />
              </div>
              <div className="space-y-1">
                <h2 className="text-base font-bold text-white">Görev kalıcı olarak silinsin mi?</h2>
                <p className="text-xs text-slate-400">
                  <strong className="text-slate-200">{task.title}</strong> ve buna ait tüm log satırları,
                  durum geçmişi ve bildirim kayıtları silinecek. Bu işlem geri alınamaz.
                </p>
                <p className="text-[11px] text-slate-500">
                  Henüz gönderilmemiş bildirimler iptal olur, telefona düşmez. Telefonunuza daha
                  önce düşmüş bildirimler orada kalır — ntfy uzaktan silmeyi desteklemiyor.
                  {!task.isTerminal && ' Görev hâlâ çalışıyor — silmek yerine durdurmayı düşünün.'}
                </p>
              </div>
            </div>

            <div className="flex justify-end gap-2 pt-1 text-xs">
              <button
                onClick={() => setConfirmDelete(false)}
                disabled={isDeleting}
                className="px-4 py-2 text-slate-400 hover:text-white disabled:opacity-50"
              >
                Vazgeç
              </button>
              <button
                onClick={handleDelete}
                disabled={isDeleting}
                className="flex items-center gap-2 px-5 py-2 rounded-xl bg-red-600 hover:bg-red-500 text-white font-semibold shadow-lg shadow-red-600/30 disabled:opacity-50"
              >
                <Trash2 className="w-4 h-4" />
                {isDeleting ? 'Siliniyor...' : 'Kalıcı Olarak Sil'}
              </button>
            </div>
          </div>
        </div>
      )}
    </div>
  );
};

/**
 * Depo bağlantısı olan alanları link, olmayanları düz metin gösterir.
 *
 * Bağlantı yalnızca agent uzak adresi bildirdiyse ve sağlayıcının yol biçimi biliniyorsa
 * üretiliyor; bu yüzden her görevde bulunmuyor.
 */
const RepoLink: React.FC<{ url?: string | null; text?: string | null; className?: string }> = ({
  url,
  text,
  className = 'text-white',
}) => {
  if (!text) return <span className={`font-mono ${className}`}>-</span>;

  if (!url) return <span className={`font-mono ${className}`}>{text}</span>;

  return (
    <a
      href={url}
      target="_blank"
      rel="noreferrer"
      className={`font-mono ${className} hover:underline inline-flex items-center gap-1`}
    >
      {text}
      <ExternalLink className="w-3 h-3" />
    </a>
  );
};
