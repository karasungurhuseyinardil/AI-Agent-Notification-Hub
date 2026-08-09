import React, { useState } from 'react';
import { AlertCircle, Check, Loader2, ShieldCheck } from 'lucide-react';
import { api, ApiError } from '@/lib/api-client';
import { useAuth } from '@/lib/auth-context';

/** Parola kuralı backend'deki ChangePasswordRequestValidator ile aynı olmalı. */
const MIN_PASSWORD_LENGTH = 12;

/**
 * Parola değiştirme. Başarılı olduğunda sunucu oturumu düşürür — kullanıcı yeni parolayla
 * tekrar girer, böylece parolayı bilen ama oturumu çalınmış bir tarayıcı dışarıda kalır.
 */
export const ChangePasswordCard: React.FC = () => {
  const { user, onUnauthorized } = useAuth();

  const [currentPassword, setCurrentPassword] = useState('');
  const [newPassword, setNewPassword] = useState('');
  const [confirmPassword, setConfirmPassword] = useState('');
  const [error, setError] = useState<string | null>(null);
  const [isSaving, setIsSaving] = useState(false);
  const [isDone, setIsDone] = useState(false);

  if (!user) {
    return null;
  }

  const handleSubmit = async (event: React.FormEvent) => {
    event.preventDefault();
    setError(null);

    if (newPassword !== confirmPassword) {
      setError('Yeni parolalar eşleşmiyor.');
      return;
    }

    if (newPassword.length < MIN_PASSWORD_LENGTH) {
      setError(`Yeni parola en az ${MIN_PASSWORD_LENGTH} karakter olmalı.`);
      return;
    }

    setIsSaving(true);

    try {
      await api.changePassword(currentPassword, newPassword);
      setIsDone(true);

      // Sunucu çerezi düşürdü; panelin de bunu bilmesi gerekiyor.
      setTimeout(onUnauthorized, 1200);
    } catch (caught) {
      setError(
        caught instanceof ApiError && caught.status === 400
          ? 'Mevcut parola yanlış.'
          : caught instanceof ApiError && caught.detail
            ? caught.detail
            : 'Parola değiştirilemedi.',
      );
    } finally {
      setIsSaving(false);
    }
  };

  return (
    <div className="p-6 rounded-2xl glass-panel space-y-4">
      <div className="flex items-center gap-3">
        <div className="p-2.5 rounded-xl bg-emerald-500/10 text-emerald-400 border border-emerald-500/20">
          <ShieldCheck className="w-5 h-5" />
        </div>
        <div>
          <h3 className="text-sm font-bold text-white">Parola Değiştir</h3>
          <p className="text-xs text-slate-400">{user.email}</p>
        </div>
      </div>

      <form onSubmit={handleSubmit} className="space-y-3">
        <input
          type="password"
          value={currentPassword}
          onChange={(event) => setCurrentPassword(event.target.value)}
          placeholder="Mevcut parola"
          autoComplete="current-password"
          required
          className="w-full px-3.5 py-2.5 rounded-xl bg-slate-900/80 border border-slate-700 text-white placeholder-slate-500 text-xs focus:outline-none focus:border-blue-500 focus:ring-1 focus:ring-blue-500"
        />

        <input
          type="password"
          value={newPassword}
          onChange={(event) => setNewPassword(event.target.value)}
          placeholder={`Yeni parola (en az ${MIN_PASSWORD_LENGTH} karakter)`}
          autoComplete="new-password"
          required
          className="w-full px-3.5 py-2.5 rounded-xl bg-slate-900/80 border border-slate-700 text-white placeholder-slate-500 text-xs focus:outline-none focus:border-blue-500 focus:ring-1 focus:ring-blue-500"
        />

        <input
          type="password"
          value={confirmPassword}
          onChange={(event) => setConfirmPassword(event.target.value)}
          placeholder="Yeni parola (tekrar)"
          autoComplete="new-password"
          required
          className="w-full px-3.5 py-2.5 rounded-xl bg-slate-900/80 border border-slate-700 text-white placeholder-slate-500 text-xs focus:outline-none focus:border-blue-500 focus:ring-1 focus:ring-blue-500"
        />

        {error && (
          <div
            role="alert"
            className="flex items-start gap-2 rounded-xl border border-red-500/20 bg-red-500/10 px-3 py-2 text-[11px] text-red-300"
          >
            <AlertCircle className="w-3.5 h-3.5 shrink-0 mt-px" />
            <span>{error}</span>
          </div>
        )}

        <button
          type="submit"
          disabled={isSaving || isDone}
          className="w-full flex items-center justify-center gap-2 px-4 py-2.5 text-xs font-semibold rounded-xl bg-blue-600 hover:bg-blue-500 disabled:opacity-60 text-white transition-all"
        >
          {isSaving && <Loader2 className="w-3.5 h-3.5 animate-spin" />}
          {isDone && <Check className="w-3.5 h-3.5" />}
          {isDone ? 'Değişti — tekrar giriş yapın' : isSaving ? 'Kaydediliyor' : 'Parolayı değiştir'}
        </button>
      </form>
    </div>
  );
};
