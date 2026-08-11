import React, { useState } from 'react';
import { AlertCircle, Bell, CheckCircle2, Loader2, Lock } from 'lucide-react';
import { api, ApiError } from '@/lib/api-client';

/** Parolanın sunucudaki en kısa geçerli uzunluğu. */
const MinimumPasswordLength = 12;

/**
 * E-postadaki bağlantının açtığı sayfa. Oturum kapısının dışında duruyor: buraya gelen
 * kişinin tanımı gereği parolası yok, giriş ekranına yönlendirmek onu çıkmaza sokardı.
 */
export const ResetPassword: React.FC = () => {
  const token = new URLSearchParams(window.location.search).get('token') ?? '';

  const [password, setPassword] = useState('');
  const [confirmation, setConfirmation] = useState('');
  const [error, setError] = useState<string | null>(null);
  const [isDone, setIsDone] = useState(false);
  const [isSubmitting, setIsSubmitting] = useState(false);

  const handleSubmit = async (event: React.FormEvent) => {
    event.preventDefault();
    setError(null);

    if (password !== confirmation) {
      setError('Parolalar birbirini tutmuyor.');
      return;
    }

    setIsSubmitting(true);

    try {
      await api.resetPassword(token, password);
      setIsDone(true);
    } catch (caught) {
      setError(
        caught instanceof ApiError && caught.status === 0
          ? 'Sunucuya ulaşılamadı. Bağlantınızı kontrol edin.'
          : caught instanceof ApiError && caught.detail
            ? caught.detail
            : 'Parola değiştirilemedi. Bağlantı geçersiz ya da süresi dolmuş olabilir.',
      );
    } finally {
      setIsSubmitting(false);
    }
  };

  return (
    <div className="min-h-screen bg-mesh flex items-center justify-center p-4 font-sans antialiased text-slate-100">
      <div className="w-full max-w-sm space-y-6">
        <div className="flex flex-col items-center gap-3 text-center">
          <div className="p-3 rounded-2xl bg-blue-500/10 border border-blue-500/20 text-blue-400">
            <Bell className="w-7 h-7" />
          </div>
          <div>
            <h1 className="text-xl font-bold text-white">Yeni parola belirleyin</h1>
            <p className="text-xs text-slate-400 mt-1">Bağlantı yalnızca bir kez kullanılabilir</p>
          </div>
        </div>

        <div className="glass-panel rounded-2xl border border-white/10 shadow-2xl p-6 space-y-4">
          {isDone ? (
            <div className="space-y-4 text-center">
              <div className="flex items-start gap-2 rounded-xl border border-emerald-500/20 bg-emerald-500/10 px-3 py-2.5 text-xs text-emerald-300 text-left">
                <CheckCircle2 className="w-4 h-4 shrink-0 mt-px" />
                <span>Parolanız değiştirildi. Yeni parolanızla giriş yapabilirsiniz.</span>
              </div>

              <a
                href="/"
                className="block w-full px-5 py-2.5 text-sm font-semibold rounded-xl bg-blue-600 hover:bg-blue-500 text-white shadow-lg shadow-blue-600/25 transition-all"
              >
                Girişe git
              </a>
            </div>
          ) : token.length === 0 ? (
            <div className="space-y-4">
              <div className="flex items-start gap-2 rounded-xl border border-red-500/20 bg-red-500/10 px-3 py-2.5 text-xs text-red-300">
                <AlertCircle className="w-4 h-4 shrink-0 mt-px" />
                <span>
                  Bağlantıda sıfırlama belirteci yok. E-postadaki adresi eksiksiz kopyaladığınızdan
                  emin olun ya da yeni bir sıfırlama isteyin.
                </span>
              </div>

              <a href="/" className="block text-center text-[11px] text-slate-400 hover:text-slate-200">
                Girişe dön
              </a>
            </div>
          ) : (
            <form onSubmit={handleSubmit} className="space-y-4">
              <div className="space-y-1.5">
                <label htmlFor="password" className="text-xs font-semibold text-slate-300">
                  Yeni parola
                </label>
                <div className="relative">
                  <Lock className="absolute left-3 top-1/2 -translate-y-1/2 w-4 h-4 text-slate-500" />
                  <input
                    id="password"
                    type="password"
                    value={password}
                    onChange={(event) => setPassword(event.target.value)}
                    autoComplete="new-password"
                    minLength={MinimumPasswordLength}
                    autoFocus
                    required
                    className="w-full pl-9 pr-3 py-2.5 rounded-xl bg-slate-900/80 border border-slate-700 text-white placeholder-slate-500 text-sm focus:outline-none focus:border-blue-500 focus:ring-1 focus:ring-blue-500"
                    placeholder="••••••••••••"
                  />
                </div>
                <p className="text-[11px] text-slate-500">En az {MinimumPasswordLength} karakter.</p>
              </div>

              <div className="space-y-1.5">
                <label htmlFor="confirmation" className="text-xs font-semibold text-slate-300">
                  Yeni parola (tekrar)
                </label>
                <div className="relative">
                  <Lock className="absolute left-3 top-1/2 -translate-y-1/2 w-4 h-4 text-slate-500" />
                  <input
                    id="confirmation"
                    type="password"
                    value={confirmation}
                    onChange={(event) => setConfirmation(event.target.value)}
                    autoComplete="new-password"
                    required
                    className="w-full pl-9 pr-3 py-2.5 rounded-xl bg-slate-900/80 border border-slate-700 text-white placeholder-slate-500 text-sm focus:outline-none focus:border-blue-500 focus:ring-1 focus:ring-blue-500"
                    placeholder="••••••••••••"
                  />
                </div>
              </div>

              {error && (
                <div
                  role="alert"
                  className="flex items-start gap-2 rounded-xl border border-red-500/20 bg-red-500/10 px-3 py-2.5 text-xs text-red-300"
                >
                  <AlertCircle className="w-4 h-4 shrink-0 mt-px" />
                  <span>{error}</span>
                </div>
              )}

              <button
                type="submit"
                disabled={isSubmitting}
                className="w-full flex items-center justify-center gap-2 px-5 py-2.5 text-sm font-semibold rounded-xl bg-blue-600 hover:bg-blue-500 disabled:opacity-60 disabled:cursor-not-allowed text-white shadow-lg shadow-blue-600/25 transition-all"
              >
                {isSubmitting && <Loader2 className="w-4 h-4 animate-spin" />}
                {isSubmitting ? 'Değiştiriliyor' : 'Parolayı değiştir'}
              </button>

              <a href="/" className="block text-center text-[11px] text-slate-400 hover:text-slate-200">
                Girişe dön
              </a>
            </form>
          )}
        </div>
      </div>
    </div>
  );
};
