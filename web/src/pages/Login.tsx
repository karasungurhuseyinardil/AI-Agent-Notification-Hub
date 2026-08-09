import React, { useState } from 'react';
import { AlertCircle, Bell, Loader2, Lock, Mail } from 'lucide-react';
import { ApiError } from '@/lib/api-client';
import { useAuth } from '@/lib/auth-context';

export const Login: React.FC = () => {
  const { login } = useAuth();

  const [email, setEmail] = useState('');
  const [password, setPassword] = useState('');
  const [error, setError] = useState<string | null>(null);
  const [isSubmitting, setIsSubmitting] = useState(false);

  const handleSubmit = async (event: React.FormEvent) => {
    event.preventDefault();
    setError(null);
    setIsSubmitting(true);

    try {
      await login(email, password);
    } catch (caught) {
      // Sunucu bilerek tek bir hata döner: hangi alanın yanlış olduğunu söylemek
      // kayıtlı e-postaları taramaya yarardı. Panel de aynı dili konuşuyor.
      setError(
        caught instanceof ApiError && caught.status === 0
          ? 'Sunucuya ulaşılamadı. Bağlantınızı kontrol edin.'
          : caught instanceof ApiError && caught.status === 429
            ? 'Çok fazla deneme yapıldı. Bir dakika sonra tekrar deneyin.'
            : 'E-posta veya parola hatalı.',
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
            <h1 className="text-xl font-bold text-white">AI Task Notifier</h1>
            <p className="text-xs text-slate-400 mt-1">Devam etmek için giriş yapın</p>
          </div>
        </div>

        <form
          onSubmit={handleSubmit}
          className="glass-panel rounded-2xl border border-white/10 shadow-2xl p-6 space-y-4"
        >
          <div className="space-y-1.5">
            <label htmlFor="email" className="text-xs font-semibold text-slate-300">
              E-posta
            </label>
            <div className="relative">
              <Mail className="absolute left-3 top-1/2 -translate-y-1/2 w-4 h-4 text-slate-500" />
              <input
                id="email"
                type="email"
                value={email}
                onChange={(event) => setEmail(event.target.value)}
                autoComplete="username"
                autoFocus
                required
                className="w-full pl-9 pr-3 py-2.5 rounded-xl bg-slate-900/80 border border-slate-700 text-white placeholder-slate-500 text-sm focus:outline-none focus:border-blue-500 focus:ring-1 focus:ring-blue-500"
                placeholder="siz@ornek.com"
              />
            </div>
          </div>

          <div className="space-y-1.5">
            <label htmlFor="password" className="text-xs font-semibold text-slate-300">
              Parola
            </label>
            <div className="relative">
              <Lock className="absolute left-3 top-1/2 -translate-y-1/2 w-4 h-4 text-slate-500" />
              <input
                id="password"
                type="password"
                value={password}
                onChange={(event) => setPassword(event.target.value)}
                autoComplete="current-password"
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
            {isSubmitting ? 'Giriş yapılıyor' : 'Giriş yap'}
          </button>
        </form>

        <p className="text-center text-[11px] text-slate-500 leading-relaxed">
          Parolanızı unuttuysanız sunucuda <span className="font-mono text-slate-400">Security__BootstrapUserPassword</span>{' '}
          değerini değiştirip veritabanındaki kullanıcıyı silmeniz gerekir; sıfırlama e-postası yoktur.
        </p>
      </div>
    </div>
  );
};
