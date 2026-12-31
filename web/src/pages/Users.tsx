import React, { useState } from 'react';
import { useQuery } from '@tanstack/react-query';
import { api } from '@/lib/api-client';
import { useAuth } from '@/lib/use-auth';
import { formatRelativeTime } from '@/lib/utils';
import { PasswordInput } from '@/components/shared/PasswordInput';
import type { PanelUser, UserRole } from '@/lib/types';
import { KeyRound, Plus, ShieldCheck, User as UserIcon, X } from 'lucide-react';

/**
 * Kullanıcı yönetimi. Yalnızca yönetici rolündeki hesaplara açıktır; menü zaten
 * gizleniyor ama sunucu her istekte rolü yeniden kontrol ediyor — bu sayfa yetkinin
 * kendisi değil, yetkinin arayüzüdür.
 *
 * Hesap silme yok: kullanıcıya ait görevler, anahtarlar ve kanallar silinseydi veri
 * geri alınamaz biçimde giderdi. Erişimi kesmenin yolu hesabı pasife almaktır; pasif
 * hesabın API anahtarları da doğrulamayı geçemez.
 */
export const Users: React.FC = () => {
  const { user: currentUser } = useAuth();

  const [isModalOpen, setIsModalOpen] = useState(false);
  const [email, setEmail] = useState('');
  const [password, setPassword] = useState('');
  const [displayName, setDisplayName] = useState('');
  const [role, setRole] = useState<UserRole>('Member');
  const [error, setError] = useState<string | null>(null);
  const [isCreating, setIsCreating] = useState(false);

  const { data: users, isLoading, isError, error: loadError, refetch } = useQuery({
    queryKey: ['users'],
    queryFn: () => api.getUsers(),
  });

  const resetForm = () => {
    setEmail('');
    setPassword('');
    setDisplayName('');
    setRole('Member');
    setError(null);
  };

  const handleCreate = async (event: React.FormEvent) => {
    event.preventDefault();
    if (isCreating) return;
    setError(null);
    setIsCreating(true);

    try {
      await api.createUser({
        email,
        password,
        displayName: displayName || undefined,
        role,
      });

      setIsModalOpen(false);
      resetForm();
      refetch();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Kullanıcı oluşturulamadı.');
    } finally {
      setIsCreating(false);
    }
  };

  const handleToggleActive = async (target: PanelUser) => {
    const verb = target.isActive ? 'pasife almak' : 'yeniden etkinleştirmek';

    if (!confirm(`${target.email} hesabını ${verb} istediğinize emin misiniz?`)) {
      return;
    }

    try {
      await api.updateUser(target.id, { isActive: !target.isActive });
      refetch();
    } catch (err) {
      alert(err instanceof Error ? err.message : 'Hesap güncellenemedi.');
    }
  };

  const handleRoleChange = async (target: PanelUser, nextRole: UserRole) => {
    try {
      await api.updateUser(target.id, { role: nextRole });
      refetch();
    } catch (err) {
      alert(err instanceof Error ? err.message : 'Rol değiştirilemedi.');
    }
  };

  const handleResetPassword = async (target: PanelUser) => {
    const next = prompt(`${target.email} için yeni parola (en az 12 karakter):`);

    if (!next) {
      return;
    }

    try {
      await api.resetUserPassword(target.id, next);
      alert('Parola sıfırlandı. Kullanıcıya güvenli bir kanaldan iletin.');
    } catch (err) {
      alert(err instanceof Error ? err.message : 'Parola sıfırlanamadı.');
    }
  };

  return (
    <div className="space-y-8 animate-in fade-in duration-300">
      <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-4">
        <div>
          <h1 className="text-2xl font-black text-white tracking-tight">Kullanıcılar</h1>
          <p className="text-xs text-slate-400 mt-1">
            Her hesap yalnızca kendi görevlerini, anahtarlarını ve bildirim kanallarını görür
          </p>
        </div>

        <button
          onClick={() => setIsModalOpen(true)}
          className="flex items-center gap-2 px-4 py-2 rounded-xl bg-blue-600 hover:bg-blue-500 text-white text-xs font-semibold shadow-lg shadow-blue-600/25 transition-all"
        >
          <Plus className="w-4 h-4" /> Yeni Kullanıcı
        </button>
      </div>

      <div className="p-6 rounded-2xl glass-panel space-y-4">
        {isLoading ? (
          <div className="py-12 text-center text-slate-400 text-xs">Yükleniyor...</div>
        ) : isError ? (
          <div className="py-12 text-center text-red-400 text-xs">
            Kullanıcılar yüklenemedi: {loadError instanceof Error ? loadError.message : 'Bilinmeyen hata'}
          </div>
        ) : (
          <div className="overflow-x-auto">
            <table className="w-full text-left text-xs">
              <thead>
                <tr className="border-b border-white/10 text-slate-400">
                  <th className="py-3 px-4 font-semibold">E-posta</th>
                  <th className="py-3 px-4 font-semibold">Ad</th>
                  <th className="py-3 px-4 font-semibold">Rol</th>
                  <th className="py-3 px-4 font-semibold">Durum</th>
                  <th className="py-3 px-4 font-semibold">Son Giriş</th>
                  <th className="py-3 px-4 font-semibold text-right">İşlem</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-white/5">
                {users?.map((item) => {
                  const isSelf = item.id === currentUser?.id;

                  return (
                    <tr key={item.id} className="hover:bg-slate-800/40 transition-colors">
                      <td className="py-3.5 px-4 font-semibold text-white">
                        <span className="flex items-center gap-2">
                          <UserIcon className="w-4 h-4 text-blue-400" />
                          {item.email}
                          {isSelf && <span className="text-[10px] text-slate-500">(siz)</span>}
                        </span>
                      </td>
                      <td className="py-3.5 px-4 text-slate-300">{item.displayName}</td>
                      <td className="py-3.5 px-4">
                        {/* Kendi rolünü değiştirmek sunucuda da reddediliyor; kutu burada
                            devre dışı ki kullanıcı reddedilecek bir işlem denemesin. */}
                        <select
                          value={item.role}
                          disabled={isSelf}
                          onChange={(event) => handleRoleChange(item, event.target.value as UserRole)}
                          className="px-2 py-1 rounded-lg bg-slate-900 border border-slate-700 text-white disabled:opacity-40 disabled:cursor-not-allowed focus:outline-none focus:border-blue-500"
                        >
                          <option value="Member">Üye</option>
                          <option value="Admin">Yönetici</option>
                        </select>
                      </td>
                      <td className="py-3.5 px-4">
                        <span
                          className={`px-2 py-0.5 rounded text-[11px] font-semibold ${
                            item.isActive
                              ? 'bg-emerald-500/10 text-emerald-400 border border-emerald-500/20'
                              : 'bg-red-500/10 text-red-400 border border-red-500/20'
                          }`}
                        >
                          {item.isActive ? 'Aktif' : 'Pasif'}
                        </span>
                        {item.lockedUntil && new Date(item.lockedUntil).getTime() > Date.now() && (
                          <span className="ml-2 text-[11px] text-amber-400">
                            kilitli · {formatRelativeTime(item.lockedUntil)}
                          </span>
                        )}
                      </td>
                      <td className="py-3.5 px-4 text-slate-400">
                        {item.lastLoginAt ? formatRelativeTime(item.lastLoginAt) : 'Hiç girmedi'}
                      </td>
                      <td className="py-3.5 px-4 text-right space-x-1">
                        <button
                          onClick={() => handleResetPassword(item)}
                          className="p-1.5 rounded-lg text-slate-400 hover:text-blue-400 hover:bg-blue-500/10 transition-colors"
                          title="Parolayı sıfırla"
                        >
                          <KeyRound className="w-4 h-4" />
                        </button>
                        <button
                          onClick={() => handleToggleActive(item)}
                          disabled={isSelf}
                          className="px-2 py-1 rounded-lg text-slate-400 hover:text-red-400 hover:bg-red-500/10 disabled:opacity-30 disabled:hover:bg-transparent disabled:hover:text-slate-400 disabled:cursor-not-allowed transition-colors"
                          title={isSelf ? 'Kendi hesabınızı pasife alamazsınız' : 'Etkinliği değiştir'}
                        >
                          {item.isActive ? 'Pasife al' : 'Etkinleştir'}
                        </button>
                      </td>
                    </tr>
                  );
                })}
                {(!users || users.length === 0) && (
                  <tr>
                    <td colSpan={6} className="py-8 text-center text-slate-500">
                      Kayıtlı kullanıcı yok.
                    </td>
                  </tr>
                )}
              </tbody>
            </table>
          </div>
        )}
      </div>

      {isModalOpen && (
        <div className="fixed inset-0 z-50 flex items-center justify-center p-4 bg-black/70 backdrop-blur-sm">
          <div className="relative w-full max-w-md p-6 glass-panel rounded-2xl border border-white/10 shadow-2xl">
            <button
              onClick={() => {
                setIsModalOpen(false);
                resetForm();
              }}
              className="absolute top-4 right-4 text-slate-400 hover:text-white"
            >
              <X className="w-5 h-5" />
            </button>

            <h2 className="text-lg font-bold text-white mb-4">Yeni Kullanıcı</h2>

            <form onSubmit={handleCreate} className="space-y-4 text-xs">
              <div>
                <label className="block text-slate-300 mb-1">E-posta</label>
                <input
                  type="email"
                  value={email}
                  onChange={(event) => setEmail(event.target.value)}
                  placeholder="kisi@ornek.com"
                  className="w-full px-3 py-2 rounded-xl bg-slate-900 border border-slate-700 text-white focus:outline-none focus:border-blue-500"
                  required
                />
              </div>

              <div>
                <label className="block text-slate-300 mb-1">Görünen Ad</label>
                <input
                  type="text"
                  value={displayName}
                  onChange={(event) => setDisplayName(event.target.value)}
                  placeholder="Boş bırakılırsa e-postadan üretilir"
                  className="w-full px-3 py-2 rounded-xl bg-slate-900 border border-slate-700 text-white focus:outline-none focus:border-blue-500"
                />
              </div>

              <div>
                <label className="block text-slate-300 mb-1">Başlangıç Parolası (en az 12 karakter)</label>
                <PasswordInput
                  value={password}
                  onChange={setPassword}
                  minLength={12}
                  required
                  autoComplete="new-password"
                  className="text-xs font-mono"
                />
                <p className="text-[11px] text-slate-500 mt-1">
                  Parolayı kullanıcıya güvenli bir kanaldan iletin; ilk girişten sonra Ayarlar'dan değiştirebilir.
                </p>
              </div>

              <div>
                <label className="block text-slate-300 mb-1">Rol</label>
                <select
                  value={role}
                  onChange={(event) => setRole(event.target.value as UserRole)}
                  className="w-full px-3 py-2 rounded-xl bg-slate-900 border border-slate-700 text-white focus:outline-none focus:border-blue-500"
                >
                  <option value="Member">Üye (yalnızca kendi verisi)</option>
                  <option value="Admin">Yönetici (kullanıcı yönetimi de yapar)</option>
                </select>
              </div>

              <div className="flex items-start gap-2 p-3 rounded-xl bg-slate-900/60 border border-white/5 text-[11px] text-slate-400">
                <ShieldCheck className="w-4 h-4 text-blue-400 shrink-0 mt-0.5" />
                <span>
                  Yönetici rolü başkasının görevlerini göremez; yalnızca hesap açıp kapatabilir.
                </span>
              </div>

              {error && (
                <p className="p-3 rounded-xl bg-red-500/10 border border-red-500/20 text-red-300">{error}</p>
              )}

              <div className="flex justify-end gap-2 pt-2">
                <button
                  type="button"
                  onClick={() => {
                    setIsModalOpen(false);
                    resetForm();
                  }}
                  className="px-4 py-2 text-slate-400 hover:text-white"
                >
                  İptal
                </button>
                <button
                  type="submit"
                  disabled={isCreating}
                  className="px-5 py-2 rounded-xl bg-blue-600 hover:bg-blue-500 disabled:opacity-60 text-white font-semibold shadow-lg shadow-blue-600/30"
                >
                  {isCreating ? 'Oluşturuluyor...' : 'Oluştur'}
                </button>
              </div>
            </form>
          </div>
        </div>
      )}
    </div>
  );
};
