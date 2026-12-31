import React, { useEffect, useRef, useState } from 'react';
import { getStoredApiKey, setStoredApiKey, DEV_API_KEY } from '@/lib/api-client';
import { Key, Check, ShieldAlert, X, Eye, EyeOff, Copy } from 'lucide-react';

interface ApiKeyModalProps {
  isOpen: boolean;
  onClose: () => void;
  onSaved?: () => void;
  /** Anahtar hiç yokken kapatılamaz kipte açılır: panel anahtarsız çalışamaz. */
  isDismissable?: boolean;
}

export const ApiKeyModal: React.FC<ApiKeyModalProps> = ({
  isOpen,
  onClose,
  onSaved,
  isDismissable = true,
}) => {
  const [keyInput, setKeyInput] = useState(getStoredApiKey());
  const [showKey, setShowKey] = useState(true);
  const [savedSuccess, setSavedSuccess] = useState(false);
  const [copied, setCopied] = useState(false);
  const saveTimerRef = useRef<ReturnType<typeof setTimeout> | undefined>(undefined);

  useEffect(() => {
    if (isOpen) {
      setKeyInput(getStoredApiKey());
      setSavedSuccess(false);
    }
  }, [isOpen]);

  useEffect(() => () => clearTimeout(saveTimerRef.current), []);

  if (!isOpen) return null;

  const handleSave = (e: React.FormEvent) => {
    e.preventDefault();
    const trimmed = keyInput.trim();
    if (!trimmed || savedSuccess) return;

    setStoredApiKey(trimmed);
    setSavedSuccess(true);
    saveTimerRef.current = setTimeout(() => {
      setSavedSuccess(false);
      if (onSaved) onSaved();
      onClose();
    }, 600);
  };

  const useDefaultDevKey = () => {
    setKeyInput(DEV_API_KEY);
  };

  const copyKey = () => {
    navigator.clipboard.writeText(keyInput);
    setCopied(true);
    setTimeout(() => setCopied(false), 2000);
  };

  return (
    <div className="fixed inset-0 z-50 flex items-center justify-center p-4 bg-black/70 backdrop-blur-sm animate-in fade-in duration-200">
      <div className="relative w-full max-w-md p-6 glass-panel rounded-2xl border border-white/10 shadow-2xl space-y-4">
        {isDismissable && (
          <button
            onClick={onClose}
            className="absolute top-4 right-4 text-slate-400 hover:text-white transition-colors"
          >
            <X className="w-5 h-5" />
          </button>
        )}

        <div className="flex items-center gap-3">
          <div className="p-3 rounded-xl bg-blue-500/10 border border-blue-500/20 text-blue-400">
            <Key className="w-6 h-6" />
          </div>
          <div>
            <h2 className="text-lg font-bold text-white">API Key Yapılandırması</h2>
            <p className="text-xs text-slate-400">
              {isDismissable
                ? 'Backend API ile iletişim anahtarı'
                : 'Panel anahtarsız istek atamaz — devam etmek için anahtarınızı girin'}
            </p>
          </div>
        </div>

        {!isDismissable && (
          <p className="text-[11px] text-slate-400 leading-relaxed">
            Anahtar backend ilk açılışında konsola bir kez yazılır
            (<span className="font-mono text-slate-300">atn_...</span>). Kaçırdıysanız
            <span className="font-mono text-slate-300"> appsettings.json</span> içindeki
            <span className="font-mono text-slate-300"> Security:BootstrapApiKey</span> ile
            kendiniz belirleyebilirsiniz. Anahtar yalnızca bu tarayıcıda saklanır.
          </p>
        )}

        <form onSubmit={handleSave} className="space-y-4">
          <div>
            <div className="flex items-center justify-between mb-1">
              <label className="text-xs font-semibold text-slate-300">
                X-Api-Key Değeri
              </label>
              <button
                type="button"
                onClick={() => setShowKey(!showKey)}
                className="text-[11px] text-blue-400 hover:text-blue-300 flex items-center gap-1"
              >
                {showKey ? <EyeOff className="w-3.5 h-3.5" /> : <Eye className="w-3.5 h-3.5" />}
                {showKey ? 'Gizle' : 'Göster'}
              </button>
            </div>

            <div className="relative">
              <input
                type={showKey ? 'text' : 'password'}
                value={keyInput}
                onChange={(e) => setKeyInput(e.target.value)}
                placeholder="atn_..."
                className="w-full pl-3.5 pr-20 py-2.5 rounded-xl bg-slate-900/80 border border-slate-700 text-white placeholder-slate-500 text-xs focus:outline-none focus:border-blue-500 focus:ring-1 focus:ring-blue-500 font-mono"
                required
              />
              <button
                type="button"
                onClick={copyKey}
                className="absolute right-2 top-2 px-2 py-1 rounded bg-slate-800 hover:bg-slate-700 text-slate-300 text-[11px] font-mono flex items-center gap-1"
              >
                {copied ? <Check className="w-3 h-3 text-emerald-400" /> : <Copy className="w-3 h-3" />}
                {copied ? 'Kopyalandı' : 'Kopyala'}
              </button>
            </div>

            {/* Yalnızca .env.local'da geliştirme anahtarı tanımlıysa görünür. */}
            {DEV_API_KEY && (
              <div className="mt-2.5 flex items-center justify-between text-[11px]">
                <span className="text-slate-400 flex items-center gap-1">
                  <ShieldAlert className="w-3.5 h-3.5 text-amber-400 shrink-0" />
                  Geliştirme Anahtarı:
                </span>
                <button
                  type="button"
                  onClick={useDefaultDevKey}
                  className="text-emerald-400 hover:underline font-mono font-bold"
                >
                  {DEV_API_KEY}
                </button>
              </div>
            )}
          </div>

          <div className="flex items-center justify-end gap-2 pt-2">
            {isDismissable && (
              <button
                type="button"
                onClick={onClose}
                className="px-4 py-2 text-xs font-medium text-slate-400 hover:text-white transition-colors"
              >
                İptal
              </button>
            )}
            <button
              type="submit"
              disabled={savedSuccess || !keyInput.trim()}
              className="flex items-center gap-2 px-5 py-2 text-xs font-semibold rounded-xl bg-blue-600 hover:bg-blue-500 disabled:opacity-60 text-white shadow-lg shadow-blue-600/25 transition-all"
            >
              {savedSuccess ? (
                <>
                  <Check className="w-4 h-4" /> Kaydedildi
                </>
              ) : (
                'Kaydet & Kullan'
              )}
            </button>
          </div>
        </form>
      </div>
    </div>
  );
};
