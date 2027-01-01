import React, { useState } from 'react';
import { useQuery, useMutation, useQueryClient } from '@tanstack/react-query';
import { api } from '@/lib/api-client';
import { formatRelativeTime } from '@/lib/utils';
import type { NotificationChannelConfig } from '@/lib/types';
import { ChannelFormModal } from '@/components/shared/ChannelFormModal';
import {
  Send,
  CheckCircle2,
  XCircle,
  Smartphone,
  BellOff,
  Bell,
  Trash2,
  Eraser,
  Pencil,
  Plus
} from 'lucide-react';

export const NotificationChannels: React.FC = () => {
  const [testingChannelId, setTestingChannelId] = useState<string | null>(null);
  const [testResponse, setTestResponse] = useState<{ channel: string; isSuccess: boolean; error?: string } | null>(null);
  const [actionError, setActionError] = useState<string | null>(null);
  const [confirmClear, setConfirmClear] = useState(false);

  // `null` kutunun kapalı olduğunu, `undefined` yeni kayıt açıldığını söyler.
  const [editing, setEditing] = useState<NotificationChannelConfig | undefined | null>(null);

  const queryClient = useQueryClient();

  const { data: channels, isLoading: channelsLoading, isError: channelsError, error: channelsQueryError } = useQuery({
    queryKey: ['notification-channels'],
    queryFn: () => api.getNotificationChannels(),
  });

  const deleteNotification = useMutation({
    mutationFn: (id: string) => api.deleteNotification(id),
    onSuccess: () => {
      setActionError(null);
      queryClient.invalidateQueries({ queryKey: ['notification-history'] });
    },
    onError: (err: Error) => setActionError(`Bildirim silinemedi: ${err.message}`),
  });

  const clearHistory = useMutation({
    mutationFn: () => api.clearNotificationHistory(),
    onSuccess: () => {
      setActionError(null);
      setConfirmClear(false);
      queryClient.invalidateQueries({ queryKey: ['notification-history'] });
    },
    onError: (err: Error) => setActionError(`Geçmiş temizlenemedi: ${err.message}`),
  });

  const toggleChannel = useMutation({
    mutationFn: ({ channel, isEnabled }: { channel: NotificationChannelConfig; isEnabled: boolean }) =>
      api.setNotificationChannelEnabled(channel, isEnabled),
    onSuccess: () => {
      setActionError(null);
      queryClient.invalidateQueries({ queryKey: ['notification-channels'] });
    },
    onError: (err: Error) => setActionError(`Kanal durumu değiştirilemedi: ${err.message}`),
  });

  const deleteChannel = useMutation({
    mutationFn: (id: string) => api.deleteNotificationChannel(id),
    onSuccess: () => {
      setActionError(null);
      queryClient.invalidateQueries({ queryKey: ['notification-channels'] });
    },
    onError: (err: Error) => setActionError(`Kanal silinemedi: ${err.message}`),
  });

  const handleDeleteChannel = (channel: NotificationChannelConfig) => {
    if (confirm(`"${channel.name}" kanalı silinsin mi? Bu kanala artık bildirim gitmez.`)) {
      deleteChannel.mutate(channel.id);
    }
  };

  const { data: history } = useQuery({
    queryKey: ['notification-history'],
    queryFn: () => api.getNotificationHistory(1, 20),
    refetchInterval: 10000,
  });

  const handleTest = async (channel: NotificationChannelConfig) => {
    setTestingChannelId(channel.id);
    setTestResponse(null);
    try {
      // Telefonlar tek tek denenir: genel uç nokta türün ilk kanalını seçer, birden fazla
      // telefon varsa yanlış cihazı titretirdi.
      const res =
        channel.channel === 'MobileApp'
          ? await api.testDevice(channel.id)
          : await api.testNotificationChannel(channel.channel, 'Kanal testi uyarısı');
      setTestResponse({
        channel: channel.name,
        isSuccess: res.isSuccess,
        error: res.error || undefined,
      });
    } catch (err) {
      setTestResponse({
        channel: channel.name,
        isSuccess: false,
        error: err instanceof Error ? err.message : 'Test başarısız oldu.',
      });
    } finally {
      setTestingChannelId(null);
    }
  };

  const readSetting = (settings: Record<string, string>, key: string) =>
    Object.entries(settings).find(([k]) => k.toLowerCase() === key.toLowerCase())?.[1];

  return (
    <div className="space-y-8 animate-in fade-in duration-300">
      {/* Header */}
      <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-4">
        <div>
          <h1 className="text-2xl font-black text-white tracking-tight">Bildirim Sağlayıcıları</h1>
          <p className="text-xs text-slate-400 mt-1">Mobil push ve dış kanal entegrasyon ayarları</p>
        </div>

        <button
          onClick={() => setEditing(undefined)}
          className="flex items-center gap-2 px-4 py-2 rounded-xl bg-blue-600 hover:bg-blue-500 text-white text-xs font-semibold shadow-lg shadow-blue-600/25 transition-all"
        >
          <Plus className="w-4 h-4" /> Yeni Kanal
        </button>
      </div>

      {/* Test Feedback Toast */}
      {testResponse && (
        <div
          className={`p-4 rounded-xl border text-xs flex items-center justify-between animate-in fade-in ${
            testResponse.isSuccess
              ? 'bg-emerald-500/10 border-emerald-500/20 text-emerald-400'
              : 'bg-red-500/10 border-red-500/20 text-red-400'
          }`}
        >
          <div className="flex items-center gap-2">
            {testResponse.isSuccess ? <CheckCircle2 className="w-4 h-4" /> : <XCircle className="w-4 h-4" />}
            <span>
              <strong>{testResponse.channel}</strong>: {testResponse.isSuccess ? 'Test bildirimi başarıyla telefona iletildi!' : testResponse.error}
            </span>
          </div>
          <button onClick={() => setTestResponse(null)} className="text-slate-400 hover:text-white">
            Kapat
          </button>
        </div>
      )}

      {actionError && (
        <div className="p-4 rounded-xl border border-red-500/20 bg-red-500/10 text-red-400 text-xs flex items-center justify-between">
          <span>{actionError}</span>
          <button onClick={() => setActionError(null)} className="text-slate-400 hover:text-white">
            Kapat
          </button>
        </div>
      )}

      {/* Active Channels Grid */}
      <div className="space-y-4">
        <h3 className="text-base font-bold text-white">Kayıtlı Kanal Yapılandırmaları</h3>
        {channelsLoading ? (
          <div className="p-8 glass-panel text-center text-slate-400 text-xs">Yükleniyor...</div>
        ) : channelsError ? (
          <div className="p-8 glass-panel text-center text-red-400 text-xs">
            Kanallar yüklenemedi: {channelsQueryError instanceof Error ? channelsQueryError.message : 'Bilinmeyen hata'}
          </div>
        ) : (
          <div className="grid grid-cols-1 md:grid-cols-2 gap-5">
            {channels?.map((ch) => (
              <div key={ch.id} className="p-6 rounded-2xl glass-panel space-y-4 flex flex-col justify-between">
                <div className="space-y-3">
                  <div className="flex items-center justify-between">
                    <div className="flex items-center gap-3">
                      <div className="p-2.5 rounded-xl bg-blue-500/10 text-blue-400 border border-blue-500/20">
                        <Smartphone className="w-5 h-5" />
                      </div>
                      <div>
                        <h4 className="text-sm font-bold text-white">{ch.name}</h4>
                        <span className="text-[11px] text-slate-400 font-mono">{ch.channel === 'MobileApp' ? 'Mobil uygulama' : `${ch.channel} Provider`}</span>
                      </div>
                    </div>
                    <button
                      onClick={() => toggleChannel.mutate({ channel: ch, isEnabled: !ch.isEnabled })}
                      disabled={toggleChannel.isPending}
                      title={
                        ch.isEnabled
                          ? 'Bildirimleri durdur — kayıtlar tutulmaya devam eder, telefona gitmez'
                          : 'Bildirimleri yeniden başlat'
                      }
                      className={`flex items-center gap-1.5 px-2.5 py-0.5 rounded-full text-xs font-semibold border transition-all disabled:opacity-50 ${
                        ch.isEnabled
                          ? 'bg-emerald-500/10 text-emerald-400 border-emerald-500/20 hover:bg-emerald-500/20'
                          : 'bg-slate-800 text-slate-400 border-slate-700 hover:text-slate-200'
                      }`}
                    >
                      {ch.isEnabled ? <Bell className="w-3 h-3" /> : <BellOff className="w-3 h-3" />}
                      {ch.isEnabled ? 'Etkin' : 'Pasif'}
                    </button>
                  </div>

                  <div className="p-3 rounded-xl bg-slate-900/60 border border-slate-800 space-y-1.5 text-xs">
                    {ch.channel === 'MobileApp' ? (
                      <div className="flex justify-between text-slate-400 gap-2">
                        <span>Platform:</span>
                        <span className="text-slate-200">
                          {readSetting(ch.settings, 'platform') === 'ios' ? 'iOS' : 'Android'}
                        </span>
                      </div>
                    ) : ch.channel === 'GitHub' || ch.channel === 'GitLab' ? (
                      <>
                        <div className="flex justify-between text-slate-400 gap-2">
                          <span>Depo:</span>
                          <span className="font-mono text-blue-400 truncate">
                            {readSetting(ch.settings, 'repository') || '-'}
                          </span>
                        </div>
                        <div className="flex justify-between text-slate-400 gap-2">
                          <span>API Adresi:</span>
                          <span className="font-mono text-slate-200 truncate">
                            {readSetting(ch.settings, 'apiUrl') ||
                              (ch.channel === 'GitHub' ? 'https://api.github.com' : 'https://gitlab.com/api/v4')}
                          </span>
                        </div>
                        {readSetting(ch.settings, 'issueNumber') && (
                          <div className="flex justify-between text-slate-400 gap-2">
                            <span>Yedek Issue:</span>
                            <span className="font-mono text-slate-200">
                              #{readSetting(ch.settings, 'issueNumber')}
                            </span>
                          </div>
                        )}
                      </>
                    ) : (
                      <>
                        <div className="flex justify-between text-slate-400 gap-2">
                          <span>Server:</span>
                          <span className="font-mono text-slate-200 truncate">
                            {readSetting(ch.settings, 'server') || 'https://ntfy.sh'}
                          </span>
                        </div>
                        <div className="flex justify-between text-slate-400 gap-2">
                          <span>Konu (Topic):</span>
                          <span className="font-mono text-blue-400 truncate">
                            {readSetting(ch.settings, 'topic') || '-'}
                          </span>
                        </div>
                      </>
                    )}
                  </div>
                </div>

                <div className="pt-2 border-t border-white/5 flex items-center justify-between gap-2">
                  <span className="text-[11px] text-slate-400">
                    Tetikleyiciler: {ch.triggerStatuses.length === 0 ? 'Terminal Durumlar' : ch.triggerStatuses.join(', ')}
                  </span>
                  <div className="flex items-center gap-1.5 shrink-0">
                    <button
                      onClick={() => setEditing(ch)}
                      title="Kanalı düzenle"
                      className="p-1.5 rounded-lg text-slate-400 hover:text-blue-400 hover:bg-blue-500/10 transition-colors"
                    >
                      <Pencil className="w-3.5 h-3.5" />
                    </button>
                    <button
                      onClick={() => handleDeleteChannel(ch)}
                      disabled={deleteChannel.isPending}
                      title="Kanalı sil"
                      className="p-1.5 rounded-lg text-slate-400 hover:text-red-400 hover:bg-red-500/10 transition-colors disabled:opacity-40"
                    >
                      <Trash2 className="w-3.5 h-3.5" />
                    </button>
                    <button
                      onClick={() => handleTest(ch)}
                      disabled={testingChannelId === ch.id}
                      className="flex items-center gap-1.5 px-3 py-1.5 rounded-xl bg-blue-600 hover:bg-blue-500 text-white text-xs font-semibold transition-all disabled:opacity-50"
                    >
                      <Send className="w-3.5 h-3.5" />
                      {testingChannelId === ch.id ? 'Test Ediliyor...' : 'Canlı Test Et'}
                    </button>
                  </div>
                </div>
              </div>
            ))}

            {channels?.length === 0 && (
              <div className="col-span-2 p-8 glass-panel text-center text-slate-400 text-xs space-y-3">
                <p>
                  Henüz bildirim kanalınız yok. Telefonunuza bildirim düşmesi için Android uygulamasından giriş yapın ya da bir ntfy konusu
                  tanımlayın.
                </p>
                <button
                  onClick={() => setEditing(undefined)}
                  className="inline-flex items-center gap-2 px-4 py-2 rounded-xl bg-blue-600 hover:bg-blue-500 text-white font-semibold"
                >
                  <Plus className="w-4 h-4" /> Kanal ekle
                </button>
              </div>
            )}
          </div>
        )}
      </div>

      {/* Notification Logs Table */}
      <div className="p-6 rounded-2xl glass-panel space-y-4">
        <div className="flex items-center justify-between gap-4">
          <h3 className="text-base font-bold text-white">Son Gönderim Geçmişi</h3>
          {history && history.items.length > 0 && (
            confirmClear ? (
              <div className="flex items-center gap-2 text-xs">
                <span className="text-slate-400">Sonuçlanmış tüm kayıtlar silinsin mi?</span>
                <button
                  onClick={() => setConfirmClear(false)}
                  className="px-2.5 py-1 text-slate-400 hover:text-white"
                >
                  Vazgeç
                </button>
                <button
                  onClick={() => clearHistory.mutate()}
                  disabled={clearHistory.isPending}
                  className="px-3 py-1 rounded-lg bg-red-600 hover:bg-red-500 text-white font-semibold disabled:opacity-50"
                >
                  {clearHistory.isPending ? 'Siliniyor...' : 'Evet, temizle'}
                </button>
              </div>
            ) : (
              <button
                onClick={() => setConfirmClear(true)}
                title="Gönderilmeyi bekleyen kayıtlar korunur"
                className="flex items-center gap-1.5 px-3 py-1.5 rounded-xl bg-slate-800/80 border border-slate-700 text-slate-300 hover:text-white hover:border-slate-600 text-xs font-semibold transition-all"
              >
                <Eraser className="w-3.5 h-3.5" />
                Geçmişi Temizle
              </button>
            )
          )}
        </div>

        <div className="overflow-x-auto">
          <table className="w-full text-left text-xs">
            <thead>
              <tr className="border-b border-white/10 text-slate-400">
                <th className="py-3 px-4 font-semibold">Kanal</th>
                <th className="py-3 px-4 font-semibold">Başlık & Mesaj</th>
                <th className="py-3 px-4 font-semibold">Durum</th>
                <th className="py-3 px-4 font-semibold">Tekrar Sayısı</th>
                <th className="py-3 px-4 font-semibold text-right">Zaman</th>
                <th className="py-3 px-4 font-semibold text-right">İşlem</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-white/5">
              {history?.items.map((item) => (
                <tr key={item.id} className="hover:bg-slate-800/40 transition-colors">
                  <td className="py-3.5 px-4 font-semibold text-white font-mono">{item.channel}</td>
                  <td className="py-3.5 px-4">
                    <p className="font-semibold text-slate-200">{item.title}</p>
                    <p className="text-slate-400 text-[11px] truncate max-w-sm">{item.body}</p>
                  </td>
                  <td className="py-3.5 px-4">
                    <span
                      className={`px-2 py-0.5 rounded text-[11px] font-semibold ${
                        item.status === 'Sent'
                          ? 'bg-emerald-500/10 text-emerald-400 border border-emerald-500/20'
                          : item.status === 'Failed'
                          ? 'bg-red-500/10 text-red-400 border border-red-500/20'
                          : 'bg-amber-500/10 text-amber-400 border border-amber-500/20'
                      }`}
                    >
                      {item.status}
                    </span>
                  </td>
                  <td className="py-3.5 px-4 text-slate-400 font-mono">{item.attemptCount}</td>
                  <td className="py-3.5 px-4 text-right text-slate-400">
                    {formatRelativeTime(item.sentAt || item.createdAt)}
                  </td>
                  <td className="py-3.5 px-4 text-right">
                    <button
                      onClick={() => deleteNotification.mutate(item.id)}
                      disabled={deleteNotification.isPending}
                      title="Bu bildirim kaydını sil"
                      className="p-1.5 rounded-lg text-slate-500 hover:text-red-400 hover:bg-red-500/10 border border-transparent hover:border-red-500/20 transition-all disabled:opacity-40"
                    >
                      <Trash2 className="w-3.5 h-3.5" />
                    </button>
                  </td>
                </tr>
              ))}
              {(!history || history.items.length === 0) && (
                <tr>
                  <td colSpan={6} className="py-8 text-center text-slate-500">
                    Bildirim kaydı bulunamadı.
                  </td>
                </tr>
              )}
            </tbody>
          </table>
        </div>
      </div>

      {editing !== null && (
        <ChannelFormModal
          channel={editing}
          onClose={() => setEditing(null)}
          onSaved={() => {
            setEditing(null);
            queryClient.invalidateQueries({ queryKey: ['notification-channels'] });
          }}
        />
      )}
    </div>
  );
};
