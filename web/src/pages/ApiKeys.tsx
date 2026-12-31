import React, { useState } from 'react';
import { useQuery } from '@tanstack/react-query';
import { api, ApiError } from '@/lib/api-client';
import type { ApiKeyScope } from '@/lib/types';
import { formatRelativeTime } from '@/lib/utils';
import {
  Key,
  Plus,
  Trash2,
  Copy,
  Check,
  ShieldCheck,
  X
} from 'lucide-react';

export const ApiKeys: React.FC = () => {
  const [isModalOpen, setIsModalOpen] = useState(false);
  const [newKeyName, setNewKeyName] = useState('');
  const [newKeyScope, setNewKeyScope] = useState<ApiKeyScope>('Agent');
  const [createdKeyRaw, setCreatedKeyRaw] = useState<string | null>(null);
  const [copied, setCopied] = useState(false);
  const [isCreating, setIsCreating] = useState(false);

  const { data: keys, isLoading, isError, error: loadError, refetch } = useQuery({
    queryKey: ['api-keys'],
    queryFn: () => api.getApiKeys(),
  });

  const handleCreate = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!newKeyName.trim() || isCreating) return;
    setIsCreating(true);
    try {
      const res = await api.createApiKey(newKeyName.trim(), newKeyScope);
      setCreatedKeyRaw(res.key);
      setNewKeyName('');
      setIsModalOpen(false);
      refetch();
    } catch (err) {
      alert(`API Key üretilemedi: ${err instanceof Error ? err.message : 'Bilinmeyen hata'}`);
    } finally {
      setIsCreating(false);
    }
  };

  const handleRevoke = async (id: string) => {
    if (!confirm('Bu API Anahtarını iptal etmek istediğinize emin misiniz?')) return;
    try {
      await api.revokeApiKey(id);
      refetch();
    } catch (err: any) {
      alert(`Anahtar iptal edilemedi: ${err.message}`);
    }
  };

  const copyToClipboard = (text: string) => {
    navigator.clipboard.writeText(text);
    setCopied(true);
    setTimeout(() => setCopied(false), 2000);
  };

  return (
    <div className="space-y-8 animate-in fade-in duration-300">
      {/* Header */}
      <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-4">
        <div>
          <h1 className="text-2xl font-black text-white tracking-tight">API Anahtarları</h1>
          <p className="text-xs text-slate-400 mt-1">Agent ve CLI erişim anahtarlarının güvenli yönetimi</p>
        </div>

        <button
          onClick={() => setIsModalOpen(true)}
          className="flex items-center gap-2 px-4 py-2 rounded-xl bg-blue-600 hover:bg-blue-500 text-white text-xs font-semibold shadow-lg shadow-blue-600/25 transition-all"
        >
          <Plus className="w-4 h-4" /> Yeni API Anahtarı Üret
        </button>
      </div>

      {/* Raw Key One-Time Warning Banner */}
      {createdKeyRaw && (
        <div className="p-6 rounded-2xl bg-amber-500/10 border border-amber-500/30 text-amber-300 space-y-3 animate-in fade-in">
          <div className="flex items-center justify-between">
            <span className="font-bold text-sm flex items-center gap-2">
              <ShieldCheck className="w-5 h-5 text-amber-400" />
              Yeni API Anahtarınız Üretildi! (ŞİMDİ KOPYALAYIN)
            </span>
            <button onClick={() => setCreatedKeyRaw(null)} className="text-amber-400 hover:text-white">
              <X className="w-4 h-4" />
            </button>
          </div>
          <p className="text-xs text-amber-200/80 leading-relaxed">
            Güvenlik gereği bu anahtar ham hâliyle bir daha gösterilmeyecektir. Yalnızca SHA-256 hash'i saklanır.
          </p>

          <div className="flex items-center gap-2 p-3 rounded-xl bg-black/60 border border-amber-500/20 font-mono text-sm">
            <span className="flex-1 text-amber-100 break-all">{createdKeyRaw}</span>
            <button
              onClick={() => copyToClipboard(createdKeyRaw)}
              className="flex items-center gap-1.5 px-3 py-1.5 rounded-lg bg-amber-500/20 hover:bg-amber-500/30 text-amber-300 text-xs font-semibold shrink-0"
            >
              {copied ? <Check className="w-4 h-4" /> : <Copy className="w-4 h-4" />}
              {copied ? 'Kopyalandı' : 'Kopyala'}
            </button>
          </div>
        </div>
      )}

      {/* API Keys Table */}
      <div className="p-6 rounded-2xl glass-panel space-y-4">
        {isLoading ? (
          <div className="py-12 text-center text-slate-400 text-xs">Yükleniyor...</div>
        ) : isError ? (
          <div className="py-12 text-center text-red-400 text-xs">
            {loadError instanceof ApiError && loadError.status === 403
              ? 'API anahtarlarını yönetmek için Admin yetkisi gerekiyor.'
              : `API anahtarları yüklenemedi: ${loadError instanceof Error ? loadError.message : 'Bilinmeyen hata'}`}
          </div>
        ) : (
          <div className="overflow-x-auto">
            <table className="w-full text-left text-xs">
              <thead>
                <tr className="border-b border-white/10 text-slate-400">
                  <th className="py-3 px-4 font-semibold">Ad</th>
                  <th className="py-3 px-4 font-semibold">Anahtar</th>
                  <th className="py-3 px-4 font-semibold">Kapsam (Scope)</th>
                  <th className="py-3 px-4 font-semibold">Durum</th>
                  <th className="py-3 px-4 font-semibold">Son Kullanım</th>
                  <th className="py-3 px-4 font-semibold text-right">İşlem</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-white/5">
                {keys?.map((k) => (
                  <tr key={k.id} className="hover:bg-slate-800/40 transition-colors">
                    <td className="py-3.5 px-4 font-semibold text-white flex items-center gap-2">
                      <Key className="w-4 h-4 text-blue-400" />
                      {k.name}
                    </td>
                    <td className="py-3.5 px-4 font-mono text-slate-300">{k.maskedKey}</td>
                    <td className="py-3.5 px-4 text-slate-400">
                      <span className="px-2 py-0.5 rounded bg-slate-800 text-[11px] font-mono text-blue-300">
                        {k.scopes}
                      </span>
                    </td>
                    <td className="py-3.5 px-4">
                      <span
                        className={`px-2 py-0.5 rounded text-[11px] font-semibold ${
                          k.isActive
                            ? 'bg-emerald-500/10 text-emerald-400 border border-emerald-500/20'
                            : 'bg-red-500/10 text-red-400 border border-red-500/20'
                        }`}
                      >
                        {/* Pasif olmanın iki nedeni var: iptal edilmiş ya da süresi dolmuş. */}
                        {k.isActive ? 'Aktif' : k.revokedAt ? 'İptal Edildi' : 'Süresi Doldu'}
                      </span>
                    </td>
                    <td className="py-3.5 px-4 text-slate-400">
                      {k.lastUsedAt ? formatRelativeTime(k.lastUsedAt) : 'Henüz kullanılmadı'}
                    </td>
                    <td className="py-3.5 px-4 text-right">
                      {k.isActive && (
                        <button
                          onClick={() => handleRevoke(k.id)}
                          className="p-1.5 rounded-lg text-slate-400 hover:text-red-400 hover:bg-red-500/10 transition-colors"
                          title="İptal Et"
                        >
                          <Trash2 className="w-4 h-4" />
                        </button>
                      )}
                    </td>
                  </tr>
                ))}
                {(!keys || keys.length === 0) && (
                  <tr>
                    <td colSpan={6} className="py-8 text-center text-slate-500">
                      Kayıtlı API Anahtarı bulunamadı.
                    </td>
                  </tr>
                )}
              </tbody>
            </table>
          </div>
        )}
      </div>

      {/* Modal */}
      {isModalOpen && (
        <div className="fixed inset-0 z-50 flex items-center justify-center p-4 bg-black/70 backdrop-blur-sm">
          <div className="relative w-full max-w-md p-6 glass-panel rounded-2xl border border-white/10 shadow-2xl">
            <button onClick={() => setIsModalOpen(false)} className="absolute top-4 right-4 text-slate-400 hover:text-white">
              <X className="w-5 h-5" />
            </button>

            <h2 className="text-lg font-bold text-white mb-4">Yeni API Anahtarı Üret</h2>

            <form onSubmit={handleCreate} className="space-y-4 text-xs">
              <div>
                <label className="block text-slate-300 mb-1">Anahtar Adı</label>
                <input
                  type="text"
                  value={newKeyName}
                  onChange={(e) => setNewKeyName(e.target.value)}
                  placeholder="Örn: claude-laptop-agent"
                  className="w-full px-3 py-2 rounded-xl bg-slate-900 border border-slate-700 text-white focus:outline-none focus:border-blue-500"
                  required
                />
              </div>

              <div>
                <label className="block text-slate-300 mb-1">Yetki Kapsamı (Scope)</label>
                <select
                  value={newKeyScope}
                  onChange={(e) => setNewKeyScope(e.target.value as ApiKeyScope)}
                  className="w-full px-3 py-2 rounded-xl bg-slate-900 border border-slate-700 text-white focus:outline-none focus:border-blue-500"
                >
                  <option value="Agent">Agent (TaskRead + TaskWrite + NotificationSend)</option>
                  <option value="Admin">Admin (Tam Yetki)</option>
                  <option value="TaskRead">TaskRead (Yalnızca Okuma)</option>
                </select>
              </div>

              <div className="flex justify-end gap-2 pt-2">
                <button type="button" onClick={() => setIsModalOpen(false)} className="px-4 py-2 text-slate-400 hover:text-white">
                  İptal
                </button>
                <button
                  type="submit"
                  disabled={isCreating}
                  className="px-5 py-2 rounded-xl bg-blue-600 hover:bg-blue-500 disabled:opacity-60 text-white font-semibold shadow-lg shadow-blue-600/30"
                >
                  {isCreating ? 'Üretiliyor...' : 'Üret'}
                </button>
              </div>
            </form>
          </div>
        </div>
      )}
    </div>
  );
};
