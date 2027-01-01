import React, { useState } from 'react';
import { useQuery } from '@tanstack/react-query';
import { api } from '@/lib/api-client';
import { StatusBadge } from '@/components/shared/StatusBadge';
import { AnalyticsPanel } from '@/components/dashboard/AnalyticsPanel';
import { useTaskStreamStatus } from '@/lib/use-task-stream-status';
import { formatCurrency, formatDuration, formatRelativeTime, formatTokens } from '@/lib/utils';
import { Link } from 'react-router-dom';
import {
  Activity,
  XCircle,
  Clock,
  Zap,
  TrendingUp,
  AlertOctagon,
  ArrowRight,
  RefreshCw,
  BellRing,
  Terminal,
  Copy,
  Check,
  Coins
} from 'lucide-react';
import { PieChart, Pie, Cell, ResponsiveContainer, Tooltip } from 'recharts';
import type { DashboardStats, TokenUsageTotals } from '@/lib/types';

const RUN_BACKEND_CMD = 'cd backend && dotnet run --project src/AiTaskNotifier.Api';

const EMPTY_TOKEN_TOTALS: TokenUsageTotals = {
  inputTokens: 0,
  outputTokens: 0,
  cacheCreationTokens: 0,
  cacheReadTokens: 0,
  totalTokens: 0,
  taskCount: 0,
  costUsd: 0,
  unpricedTaskCount: 0,
};

// Backend kapalıyken panel tamamen bloklanmasın: sıfır değerli iskelet üzerine
// ince bir çevrimdışı bandı gösteriyoruz.
const EMPTY_STATS: DashboardStats = {
  activeCount: 0,
  pendingCount: 0,
  waitingCount: 0,
  succeededCount: 0,
  failedCount: 0,
  cancelledCount: 0,
  totalCount: 0,
  todayCount: 0,
  totalDurationMs: 0,
  averageDurationMs: 0,
  successRate: 0,
  longestTask: null,
  latestFailure: null,
  recentTasks: [],
  notifications: {
    pending: 0,
    sent: 0,
    failed: 0,
    lastSentAt: null,
    recentlyFailed: 0,
  },
  tokenUsage: {
    today: EMPTY_TOKEN_TOTALS,
    lastSevenDays: EMPTY_TOKEN_TOTALS,
  },
  generatedAt: new Date().toISOString(),
};

export const Dashboard: React.FC = () => {
  const [testSending, setTestSending] = useState(false);
  const [testResult, setTestResult] = useState<string | null>(null);
  const [copiedCmd, setCopiedCmd] = useState(false);

  const { isLive } = useTaskStreamStatus();

  // Akış açıkken yoklama emniyet kemeri olarak kalıyor, ana yol değil: sunucu bir olayı
  // duyuramadan yeniden başlarsa panel bir dakika içinde yine de kendine gelsin.
  const { data, isLoading, isError, isFetching, refetch } = useQuery({
    queryKey: ['dashboard-stats'],
    queryFn: () => api.getDashboardStats(10),
    refetchInterval: isLive ? 60000 : 10000,
  });

  const stats = data ?? EMPTY_STATS;
  const isOffline = isError || !data;

  const handleTestNotification = async () => {
    setTestSending(true);
    setTestResult(null);
    try {
      const channel = (await api.getNotificationChannels()).find((item) => item.isEnabled);
      if (!channel) {
        setTestResult('🔴 Etkin bildirim kanalı yok. Bildirimler sayfasından bir kanal açın.');
        return;
      }
      const res =
        channel.channel === 'MobileApp'
          ? await api.testDevice(channel.id)
          : await api.testNotificationChannel(channel.channel, 'Dashboard test uyarısı');
      if (res.isSuccess) {
        setTestResult(`🟢 Bildirim gönderildi: ${channel.name}`);
      } else {
        setTestResult(`🔴 Hata: ${res.error}`);
      }
    } catch (err: any) {
      setTestResult(`🔴 API Hatası: ${err.message}`);
    } finally {
      setTestSending(false);
    }
  };

  const copyRunCmd = () => {
    navigator.clipboard.writeText(RUN_BACKEND_CMD);
    setCopiedCmd(true);
    setTimeout(() => setCopiedCmd(false), 2000);
  };

  if (isLoading) {
    return (
      <div className="flex items-center justify-center min-h-[400px]">
        <div className="flex flex-col items-center gap-3">
          <RefreshCw className="w-8 h-8 text-blue-500 animate-spin" />
          <p className="text-sm text-slate-400 font-medium">Dashboard verileri yükleniyor...</p>
        </div>
      </div>
    );
  }

  const pieData = [
    { name: 'Başarılı', value: stats.succeededCount, color: '#10b981' },
    { name: 'Hatalı', value: stats.failedCount, color: '#ef4444' },
    { name: 'Çalışıyor', value: stats.activeCount, color: '#3b82f6' },
    { name: 'Bekliyor', value: stats.waitingCount, color: '#a855f7' },
    { name: 'Sırada', value: stats.pendingCount, color: '#64748b' },
    { name: 'İptal', value: stats.cancelledCount, color: '#f59e0b' },
  ].filter((d) => d.value > 0);

  return (
    <div className="space-y-8 animate-in fade-in duration-300">
      {/* Backend kapalıyken: panel bloklanmaz, sadece bu bant çıkar */}
      {isOffline && (
        <div className="p-4 rounded-2xl glass-panel border border-amber-500/25 flex flex-wrap items-center gap-3 animate-in fade-in">
          <div className="flex items-start gap-3 flex-1 min-w-[260px]">
            <div className="p-2 rounded-xl bg-amber-500/10 border border-amber-500/20 text-amber-400 shrink-0">
              <AlertOctagon className="w-4 h-4" />
            </div>
            <div className="min-w-0">
              <p className="text-xs font-bold text-white">
                API çevrimdışı — veriler boş gösteriliyor
              </p>
              <p className="text-[11px] text-slate-400 mt-0.5 leading-relaxed">
                <code className="text-blue-300 font-mono">npm run dev</code> backend'i otomatik
                başlatır. Başlamadıysa elle çalıştırabilirsin:
              </p>
            </div>
          </div>

          <div className="flex items-center gap-2 flex-wrap">
            <div className="px-3 py-2 rounded-xl bg-black/70 border border-slate-800 flex items-center gap-2 text-[11px] font-mono text-emerald-400 min-w-0 max-w-[420px]">
              <Terminal className="w-3.5 h-3.5 text-slate-500 shrink-0" />
              <span className="truncate">{RUN_BACKEND_CMD}</span>
              <button
                onClick={copyRunCmd}
                className="p-1 rounded bg-slate-800 text-slate-300 hover:text-white shrink-0"
                title="Komutu Kopyala"
              >
                {copiedCmd ? <Check className="w-3.5 h-3.5 text-emerald-400" /> : <Copy className="w-3.5 h-3.5" />}
              </button>
            </div>

            <button
              onClick={() => refetch()}
              disabled={isFetching}
              className="flex items-center gap-2 px-4 py-2 rounded-xl bg-blue-600 hover:bg-blue-500 text-white text-[11px] font-semibold transition-all disabled:opacity-50"
            >
              <RefreshCw className={`w-3.5 h-3.5 ${isFetching ? 'animate-spin' : ''}`} />
              Yeniden Dene
            </button>
          </div>
        </div>
      )}

      {stats.notifications.recentlyFailed > 0 && (
        <Link
          to="/notifications"
          className="flex items-start gap-3 p-4 rounded-2xl glass-panel border border-red-500/25 hover:border-red-500/40 transition-colors"
        >
          <AlertOctagon className="w-4 h-4 mt-0.5 text-red-400 shrink-0" />
          <div className="min-w-0">
            <p className="text-xs font-bold text-white">
              Son 24 saatte {stats.notifications.recentlyFailed} bildirim telefona ulaşmadı
            </p>
            {stats.notifications.recentError && (
              <p className="text-[11px] text-slate-400 mt-0.5 line-clamp-2 break-words">
                {stats.notifications.recentError}
              </p>
            )}
          </div>
        </Link>
      )}

      {/* Top Header & Actions */}
      <div className="flex flex-col md:flex-row md:items-center justify-between gap-4">
        <div>
          <h1 className="text-2xl font-black text-white tracking-tight flex items-center gap-2">
            Kontrol Paneli
            {isLive && (
              <span
                className="inline-flex items-center gap-1.5 px-2 py-1 rounded-lg bg-emerald-500/10 border border-emerald-500/20 text-[10px] font-semibold text-emerald-400"
                title="Değişiklikler sunucudan anlık geliyor"
              >
                <span className="w-1.5 h-1.5 rounded-full bg-emerald-400 animate-pulse" />
                CANLI
              </span>
            )}
          </h1>
          <p className="text-xs text-slate-400 mt-1">
            Agent çalışan görevleri ve bildirim durumunun canlı izlenmesi
          </p>
        </div>

        <div className="flex items-center gap-3">
          <button
            onClick={handleTestNotification}
            disabled={testSending}
            className="flex items-center gap-2 px-4 py-2 rounded-xl bg-gradient-to-r from-purple-600 to-indigo-600 hover:from-purple-500 hover:to-indigo-500 text-white text-xs font-semibold shadow-lg shadow-indigo-500/20 transition-all disabled:opacity-50"
          >
            <BellRing className={`w-4 h-4 ${testSending ? 'animate-bounce' : ''}`} />
            {testSending ? 'Gönderiliyor...' : 'Test Uyarısı At'}
          </button>

          <button
            onClick={() => refetch()}
            className="p-2.5 rounded-xl glass-card text-slate-400 hover:text-white transition-colors"
            title="Verileri Yenile"
          >
            <RefreshCw className="w-4 h-4" />
          </button>
        </div>
      </div>

      {testResult && (
        <div className="p-3 rounded-xl bg-slate-900/80 border border-slate-700 text-xs text-slate-200 flex items-center justify-between animate-in fade-in">
          <span>{testResult}</span>
          <button onClick={() => setTestResult(null)} className="text-slate-400 hover:text-white text-xs">
            Kapat
          </button>
        </div>
      )}

      {/* Primary KPI Grid */}
      <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-3 xl:grid-cols-5 gap-5">
        <div className="p-5 rounded-2xl glass-panel relative overflow-hidden group">
          <div className="flex items-center justify-between">
            <span className="text-xs font-medium text-slate-400">Aktif Görevler</span>
            <div className="p-2.5 rounded-xl bg-blue-500/10 text-blue-400 border border-blue-500/20">
              <Zap className="w-5 h-5 animate-pulse" />
            </div>
          </div>
          <p className="text-3xl font-black text-white mt-3">{stats.activeCount}</p>
          <span className="text-[11px] text-blue-400/80 font-medium mt-1 inline-block">
            {stats.activeCount > 0 ? 'İşlemler yürütülüyor' : 'Çalışan görev yok'}
          </span>
        </div>

        <div className="p-5 rounded-2xl glass-panel relative overflow-hidden group">
          <div className="flex items-center justify-between">
            <span className="text-xs font-medium text-slate-400">Bugünkü Görevler</span>
            <div className="p-2.5 rounded-xl bg-purple-500/10 text-purple-400 border border-purple-500/20">
              <Activity className="w-5 h-5" />
            </div>
          </div>
          <p className="text-3xl font-black text-white mt-3">{stats.todayCount}</p>
          <span className="text-[11px] text-slate-400 font-medium mt-1 inline-block">
            Toplam: {stats.totalCount} görev
          </span>
        </div>

        <div className="p-5 rounded-2xl glass-panel relative overflow-hidden group">
          <div className="flex items-center justify-between">
            <span className="text-xs font-medium text-slate-400">Başarı Oranı</span>
            <div className="p-2.5 rounded-xl bg-emerald-500/10 text-emerald-400 border border-emerald-500/20">
              <TrendingUp className="w-5 h-5" />
            </div>
          </div>
          <p className="text-3xl font-black text-emerald-400 mt-3">
            {(stats.successRate * 100).toFixed(1)}%
          </p>
          <span className="text-[11px] text-emerald-400/80 font-medium mt-1 inline-block">
            {stats.succeededCount} başarılı / {stats.failedCount} hatalı
          </span>
        </div>

        <div className="p-5 rounded-2xl glass-panel relative overflow-hidden group">
          <div className="flex items-center justify-between">
            <span className="text-xs font-medium text-slate-400">Ortalama Süre</span>
            <div className="p-2.5 rounded-xl bg-amber-500/10 text-amber-400 border border-amber-500/20">
              <Clock className="w-5 h-5" />
            </div>
          </div>
          <p className="text-3xl font-black text-white mt-3">
            {formatDuration(stats.averageDurationMs)}
          </p>
          <span className="text-[11px] text-slate-400 font-medium mt-1 inline-block">
            Toplam süre: {formatDuration(stats.totalDurationMs)}
          </span>
        </div>

        <div className="p-5 rounded-2xl glass-panel relative overflow-hidden group">
          <div className="flex items-center justify-between">
            <span className="text-xs font-medium text-slate-400">Bugünkü Token</span>
            <div className="p-2.5 rounded-xl bg-cyan-500/10 text-cyan-400 border border-cyan-500/20">
              <Coins className="w-5 h-5" />
            </div>
          </div>
          <p className="text-3xl font-black text-white mt-3">
            {formatTokens(stats.tokenUsage.today.totalTokens)}
          </p>
          <span className="text-[11px] text-slate-400 font-medium mt-1 inline-block">
            7 gün: {formatTokens(stats.tokenUsage.lastSevenDays.totalTokens)} ·{' '}
            {stats.tokenUsage.today.taskCount} görev
          </span>
          <div className="mt-2 pt-2 border-t border-white/5 flex items-baseline justify-between">
            <span className="text-sm font-bold text-emerald-400">
              {formatCurrency(stats.tokenUsage.today.costUsd)}
            </span>
            <span className="text-[11px] text-slate-400 font-medium">
              7 gün: {formatCurrency(stats.tokenUsage.lastSevenDays.costUsd)}
            </span>
          </div>
          {/* Fiyatı tanımlı olmayan model varsa rakam eksik; sessizce göstermek yanıltırdı. */}
          {stats.tokenUsage.lastSevenDays.unpricedTaskCount > 0 && (
            <span className="text-[11px] text-amber-400/80 font-medium mt-1 inline-block">
              {stats.tokenUsage.lastSevenDays.unpricedTaskCount} görevin modeli fiyatlanmadı
            </span>
          )}
        </div>
      </div>

      {/* Middle Grid: Charts & Highlights */}
      <div className="grid grid-cols-1 lg:grid-cols-3 gap-6">
        {/* Task Distribution Pie Chart */}
        <div className="p-6 rounded-2xl glass-panel space-y-4">
          <h3 className="text-sm font-bold text-white flex items-center justify-between">
            <span>Görev Dağılımı</span>
            <span className="text-[11px] font-normal text-slate-400">Toplam {stats.totalCount}</span>
          </h3>
          <div className="h-48 w-full flex items-center justify-center">
            {pieData.length > 0 ? (
              <ResponsiveContainer width="100%" height="100%">
                <PieChart>
                  <Pie
                    data={pieData}
                    cx="50%"
                    cy="50%"
                    innerRadius={50}
                    outerRadius={75}
                    paddingAngle={5}
                    dataKey="value"
                  >
                    {pieData.map((entry, index) => (
                      <Cell key={`cell-${index}`} fill={entry.color} />
                    ))}
                  </Pie>
                  <Tooltip
                    contentStyle={{
                      backgroundColor: '#0f172a',
                      borderColor: 'rgba(255,255,255,0.1)',
                      borderRadius: '0.75rem',
                      color: '#fff',
                      fontSize: '12px',
                    }}
                  />
                </PieChart>
              </ResponsiveContainer>
            ) : (
              <p className="text-xs text-slate-500">Henüz verisi oluşan görev yok</p>
            )}
          </div>
          <div className="grid grid-cols-2 gap-2 pt-2 border-t border-white/5">
            {pieData.map((d) => (
              <div key={d.name} className="flex items-center gap-2 text-xs">
                <span className="w-2.5 h-2.5 rounded-full shrink-0" style={{ backgroundColor: d.color }} />
                <span className="text-slate-400">{d.name}:</span>
                <span className="font-bold text-white">{d.value}</span>
              </div>
            ))}
          </div>
        </div>

        {/* Highlights: Longest Task & Latest Failure */}
        <div className="lg:col-span-2 grid grid-cols-1 md:grid-cols-2 gap-6">
          {/* Longest Task */}
          <div className="p-6 rounded-2xl glass-panel space-y-3 flex flex-col justify-between">
            <div>
              <div className="flex items-center justify-between mb-2">
                <span className="text-xs font-semibold text-amber-400 flex items-center gap-1.5">
                  <Clock className="w-4 h-4" /> En Uzun Görev
                </span>
                {stats.longestTask && (
                  <StatusBadge
                    status={stats.longestTask.status}
                    interrupted={stats.longestTask.interruptedByUser}
                  />
                )}
              </div>
              {stats.longestTask ? (
                <>
                  <h4 className="text-base font-bold text-white truncate">{stats.longestTask.title}</h4>
                  <p className="text-xs text-slate-400 mt-1">
                    {stats.longestTask.project || 'Proje yok'} · {stats.longestTask.agentName || 'agent'}
                  </p>
                  <div className="mt-4 p-3 rounded-xl bg-slate-900/60 border border-slate-800 flex items-center justify-between text-xs">
                    <span className="text-slate-400">Çalışma Süresi:</span>
                    <span className="font-mono font-bold text-amber-300">
                      {formatDuration(stats.longestTask.durationMs)}
                    </span>
                  </div>
                </>
              ) : (
                <p className="text-xs text-slate-500 py-6">Kayıtlı uzun görev yok</p>
              )}
            </div>
            {stats.longestTask && (
              <Link
                to={`/tasks/${stats.longestTask.id}`}
                className="inline-flex items-center justify-between text-xs font-semibold text-blue-400 hover:text-blue-300 transition-colors pt-2"
              >
                <span>Görev Detayına Git</span>
                <ArrowRight className="w-4 h-4" />
              </Link>
            )}
          </div>

          {/* Latest Failure */}
          <div className="p-6 rounded-2xl glass-panel space-y-3 flex flex-col justify-between">
            <div>
              <div className="flex items-center justify-between mb-2">
                <span className="text-xs font-semibold text-red-400 flex items-center gap-1.5">
                  <XCircle className="w-4 h-4" /> Son Hata
                </span>
                {stats.latestFailure && <StatusBadge status={stats.latestFailure.status} />}
              </div>
              {stats.latestFailure ? (
                <>
                  <h4 className="text-base font-bold text-white truncate">{stats.latestFailure.title}</h4>
                  <p className="text-xs text-slate-400 mt-1 truncate">
                    {stats.latestFailure.errorMessage || 'Hata mesajı belirtilmedi'}
                  </p>
                  <div className="mt-4 p-3 rounded-xl bg-red-950/20 border border-red-500/20 text-xs text-red-300 flex items-center justify-between">
                    <span className="text-slate-400">Zaman:</span>
                    <span>{formatRelativeTime(stats.latestFailure.completedAt || stats.latestFailure.startedAt)}</span>
                  </div>
                </>
              ) : (
                <p className="text-xs text-slate-500 py-6">Kayıtlı hatalı görev yok 🎉</p>
              )}
            </div>
            {stats.latestFailure && (
              <Link
                to={`/tasks/${stats.latestFailure.id}`}
                className="inline-flex items-center justify-between text-xs font-semibold text-red-400 hover:text-red-300 transition-colors pt-2"
              >
                <span>Hata İncelemesine Git</span>
                <ArrowRight className="w-4 h-4" />
              </Link>
            )}
          </div>
        </div>
      </div>

      {/* Günlük trend, ortalama süre ve hata sınıflandırması */}
      <AnalyticsPanel />

      {/* Recent Tasks Table */}
      <div className="p-6 rounded-2xl glass-panel space-y-4">
        <div className="flex items-center justify-between">
          <div>
            <h3 className="text-base font-bold text-white">Son Görevler</h3>
            <p className="text-xs text-slate-400">En son tetiklenen 10 görev akışı</p>
          </div>
          <Link
            to="/tasks"
            className="flex items-center gap-1 text-xs font-semibold text-blue-400 hover:text-blue-300 transition-colors"
          >
            <span>Tümünü Gör</span>
            <ArrowRight className="w-4 h-4" />
          </Link>
        </div>

        <div className="overflow-x-auto">
          <table className="w-full text-left text-xs">
            <thead>
              <tr className="border-b border-white/10 text-slate-400">
                <th className="py-3 px-4 font-semibold">Görev</th>
                <th className="py-3 px-4 font-semibold">Durum</th>
                <th className="py-3 px-4 font-semibold">Proje / Dal</th>
                <th className="py-3 px-4 font-semibold">Agent</th>
                <th className="py-3 px-4 font-semibold">Süre</th>
                <th className="py-3 px-4 font-semibold text-right">Başlangıç</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-white/5">
              {stats.recentTasks.map((task) => (
                <tr
                  key={task.id}
                  className="hover:bg-slate-800/40 transition-colors group cursor-pointer"
                >
                  <td className="py-3.5 px-4 font-semibold text-white">
                    <Link to={`/tasks/${task.id}`} className="hover:text-blue-400 transition-colors">
                      {task.title}
                    </Link>
                  </td>
                  <td className="py-3.5 px-4">
                    <StatusBadge status={task.status} interrupted={task.interruptedByUser} />
                  </td>
                  <td className="py-3.5 px-4 text-slate-300 font-mono">
                    {task.project ? `${task.project} (${task.branch || 'main'})` : '-'}
                  </td>
                  <td className="py-3.5 px-4 text-slate-400 font-mono">
                    {task.agentName || '-'}
                  </td>
                  <td className="py-3.5 px-4 font-mono text-slate-300">
                    {formatDuration(task.durationMs)}
                  </td>
                  <td className="py-3.5 px-4 text-right text-slate-400">
                    {formatRelativeTime(task.startedAt)}
                  </td>
                </tr>
              ))}
              {stats.recentTasks.length === 0 && (
                <tr>
                  <td colSpan={6} className="py-8 text-center text-slate-500">
                    {isOffline
                      ? 'API çevrimdışı olduğu için görevler listelenemiyor.'
                      : 'Henüz kayıtlı bir görev bulunmuyor.'}
                  </td>
                </tr>
              )}
            </tbody>
          </table>
        </div>
      </div>
    </div>
  );
};
