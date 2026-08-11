import React, { useState } from 'react';
import { AlertCircle, Bell, CheckCircle2, Loader2, Lock, Mail, User } from 'lucide-react';
import { api, ApiError } from '@/lib/api-client';
import { useAuth } from '@/lib/auth-context';
import { cn } from '@/lib/utils';

/** Parolanın sunucudaki en kısa geçerli uzunluğu. */
const MinimumPasswordLength = 12;

type Mode = 'login' | 'register' | 'forgot';

export const Login: React.FC = () => {
  const { login, register, registrationEnabled, passwordResetEnabled } = useAuth();

  const [mode, setMode] = useState<Mode>('login');
  const [email, setEmail] = useState('');
  const [password, setPassword] = useState('');
  const [displayName, setDisplayName] = useState('');
  const [error, setError] = useState<string | null>(null);
  const [notice, setNotice] = useState<string | null>(null);
  const [isSubmitting, setIsSubmitting] = useState(false);

  const switchMode = (next: Mode) => {
    setMode(next);
    setError(null);
    setNotice(null);
  };

  const describe = (caught: unknown, fallback: string): string => {
    if (caught instanceof ApiError && caught.status === 0) {
      return 'Sunucuya ulaşılamadı. Bağlantınızı kontrol edin.';
    }

    if (caught instanceof ApiError && caught.status === 429) {
      return 'Çok fazla deneme yapıldı. Bir dakika sonra tekrar deneyin.';
    }

    // Sunucunun anlattığı hata varsa onu göster (ör. "Bu e-posta ile bir hesap zaten var").
    if (caught instanceof ApiError && caught.detail) {
      return caught.detail;
    }

    return fallback;
  };

  const handleSubmit = async (event: React.FormEvent) => {
    event.preventDefault();
    setError(null);
    setNotice(null);
    setIsSubmitting(true);

    try {
      if (mode === 'login') {
        await login(email, password);
      } else if (mode === 'register') {
        await register(email, password, displayName || undefined);
      } else {
        await api.forgotPassword(email);

        // Adres kayıtlı olmasa da aynı mesaj gösterilir; sunucu da aynı cevabı veriyor.
        // Farklı davranmak, kayıtlı e-postaları sorgulamaya yarardı.
        setNotice(
          'Adres kayıtlıysa sıfırlama bağlantısı gönderildi. Gelen kutunuzu ve gereksiz posta klasörünü kontrol edin.',
        );
      }
    } catch (caught) {
      setError(
        describe(
          caught,
          mode === 'login'
            ? 'E-posta veya parola hatalı.'
            : mode === 'register'
              ? 'Hesap açılamadı.'
              : 'Sıfırlama bağlantısı gönderilemedi.',
        ),
      );
    } finally {
      setIsSubmitting(false);
    }
  };

  const submitLabel =
    mode === 'login' ? 'Giriş yap' : mode === 'register' ? 'Hesap aç' : 'Sıfırlama bağlantısı gönder';

  const busyLabel =
    mode === 'login' ? 'Giriş yapılıyor' : mode === 'register' ? 'Hesap açılıyor' : 'Gönderiliyor';

  return (
    <div className="min-h-screen bg-mesh flex items-center justify-center p-4 font-sans antialiased text-slate-100">
      <div className="w-full max-w-sm space-y-6">
        <div className="flex flex-col items-center gap-3 text-center">
          <div className="p-3 rounded-2xl bg-blue-500/10 border border-blue-500/20 text-blue-400">
            <Bell className="w-7 h-7" />
          </div>
          <div>
            <h1 className="text-xl font-bold text-white">AI Task Notifier</h1>
            <p className="text-xs text-slate-400 mt-1">
              {mode === 'forgot' ? 'Parolanızı sıfırlayın' : 'Devam etmek için giriş yapın'}
            </p>
          </div>
        </div>

        <form
          onSubmit={handleSubmit}
          className="glass-panel rounded-2xl border border-white/10 shadow-2xl p-6 space-y-4"
        >
          {/* Sekmeler yalnızca kayıt açıkken görünür; kapalıyken tek bir giriş formu kalır. */}
          {registrationEnabled && mode !== 'forgot' && (
            <div className="flex p-1 rounded-xl bg-slate-900/60 border border-white/5 text-xs font-semibold">
              {(['login', 'register'] as const).map((tab) => (
                <button
                  key={tab}
                  type="button"
                  onClick={() => switchMode(tab)}
                  className={cn(
                    'flex-1 py-2 rounded-lg transition-colors',
                    mode === tab ? 'bg-blue-600 text-white shadow-md shadow-blue-600/20' : 'text-slate-400 hover:text-slate-200',
                  )}
                >
                  {tab === 'login' ? 'Giriş yap' : 'Kayıt ol'}
                </button>
              ))}
            </div>
          )}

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

          {mode === 'register' && (
            <div className="space-y-1.5">
              <label htmlFor="displayName" className="text-xs font-semibold text-slate-300">
                Görünen ad <span className="text-slate-500 font-normal">(isteğe bağlı)</span>
              </label>
              <div className="relative">
                <User className="absolute left-3 top-1/2 -translate-y-1/2 w-4 h-4 text-slate-500" />
                <input
                  id="displayName"
                  type="text"
                  value={displayName}
                  onChange={(event) => setDisplayName(event.target.value)}
                  className="w-full pl-9 pr-3 py-2.5 rounded-xl bg-slate-900/80 border border-slate-700 text-white placeholder-slate-500 text-sm focus:outline-none focus:border-blue-500 focus:ring-1 focus:ring-blue-500"
                  placeholder="Boş bırakılırsa e-postadan üretilir"
                />
              </div>
            </div>
          )}

          {mode !== 'forgot' && (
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
                  autoComplete={mode === 'register' ? 'new-password' : 'current-password'}
                  minLength={mode === 'register' ? MinimumPasswordLength : undefined}
                  required
                  className="w-full pl-9 pr-3 py-2.5 rounded-xl bg-slate-900/80 border border-slate-700 text-white placeholder-slate-500 text-sm focus:outline-none focus:border-blue-500 focus:ring-1 focus:ring-blue-500"
                  placeholder="••••••••••••"
                />
              </div>
              {mode === 'register' && (
                <p className="text-[11px] text-slate-500">En az {MinimumPasswordLength} karakter.</p>
              )}
            </div>
          )}

          {error && (
            <div
              role="alert"
              className="flex items-start gap-2 rounded-xl border border-red-500/20 bg-red-500/10 px-3 py-2.5 text-xs text-red-300"
            >
              <AlertCircle className="w-4 h-4 shrink-0 mt-px" />
              <span>{error}</span>
            </div>
          )}

          {notice && (
            <div className="flex items-start gap-2 rounded-xl border border-emerald-500/20 bg-emerald-500/10 px-3 py-2.5 text-xs text-emerald-300">
              <CheckCircle2 className="w-4 h-4 shrink-0 mt-px" />
              <span>{notice}</span>
            </div>
          )}

          <button
            type="submit"
            disabled={isSubmitting}
            className="w-full flex items-center justify-center gap-2 px-5 py-2.5 text-sm font-semibold rounded-xl bg-blue-600 hover:bg-blue-500 disabled:opacity-60 disabled:cursor-not-allowed text-white shadow-lg shadow-blue-600/25 transition-all"
          >
            {isSubmitting && <Loader2 className="w-4 h-4 animate-spin" />}
            {isSubmitting ? busyLabel : submitLabel}
          </button>

          {mode === 'forgot' ? (
            <button
              type="button"
              onClick={() => switchMode('login')}
              className="w-full text-center text-[11px] text-slate-400 hover:text-slate-200"
            >
              Girişe dön
            </button>
          ) : (
            // Bağlantı yalnızca sunucuda e-posta gönderimi yapılandırıldığında çıkar;
            // yoksa tıklayana asla ulaşmayacak bir e-posta vaat edilmiş olurdu.
            passwordResetEnabled && (
              <button
                type="button"
                onClick={() => switchMode('forgot')}
                className="w-full text-center text-[11px] text-slate-400 hover:text-slate-200"
              >
                Parolamı unuttum
              </button>
            )
          )}
        </form>

        {!passwordResetEnabled && mode !== 'forgot' && (
          <p className="text-center text-[11px] text-slate-500 leading-relaxed">
            Parolanızı unuttuysanız yöneticinizden sıfırlamasını isteyin; panelin Kullanıcılar
            ekranından yeni bir parola verebilir.
          </p>
        )}
      </div>
    </div>
  );
};
