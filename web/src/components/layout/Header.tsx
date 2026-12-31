import React, { useState, useEffect } from 'react';
import { useQueryClient } from '@tanstack/react-query';
import { api, useStoredApiKey } from '@/lib/api-client';
import { ApiKeyModal } from '@/components/shared/ApiKeyModal';
import { useAuth } from '@/lib/use-auth';
import { Key, Activity, LogOut, Wifi, WifiOff } from 'lucide-react';

export const Header: React.FC = () => {
  const { loginRequired, user, logout } = useAuth();
  const queryClient = useQueryClient();
  const [isOnline, setIsOnline] = useState<boolean | null>(null);
  const [isKeyModalOpen, setIsKeyModalOpen] = useState(false);
  const hasKey = Boolean(useStoredApiKey());

  const checkBackend = async () => {
    try {
      await api.checkHealth();
      setIsOnline(true);
    } catch {
      setIsOnline(false);
    }
  };

  useEffect(() => {
    checkBackend();
    const interval = setInterval(checkBackend, 10000);
    return () => clearInterval(interval);
  }, []);

  return (
    <>
      <header className="sticky top-0 z-40 w-full h-16 glass-panel border-b border-white/10 px-6 flex items-center justify-between">
        <div className="flex items-center gap-3">
          <div className="p-2 rounded-xl bg-gradient-to-tr from-blue-600 to-indigo-500 text-white shadow-lg shadow-blue-500/20">
            <Activity className="w-5 h-5" />
          </div>
          <div>
            <h1 className="text-base font-bold text-white tracking-wide">AI Task Notifier</h1>
            <p className="text-[10px] text-slate-400 font-medium">Agent Notification Hub</p>
          </div>
        </div>

        <div className="flex items-center gap-3">
          {/* Backend Status Indicator */}
          <div className="flex items-center gap-2 px-3 py-1.5 rounded-full bg-slate-900/60 border border-slate-800 text-xs">
            {isOnline === true ? (
              <>
                <span className="relative flex h-2 w-2">
                  <span className="animate-ping absolute inline-flex h-full w-full rounded-full bg-emerald-400 opacity-75"></span>
                  <span className="relative inline-flex rounded-full h-2 w-2 bg-emerald-500"></span>
                </span>
                <Wifi className="w-3.5 h-3.5 text-emerald-400" />
                <span className="text-emerald-400 font-medium text-[11px]">API Bağlı</span>
              </>
            ) : isOnline === false ? (
              <>
                <WifiOff className="w-3.5 h-3.5 text-red-400" />
                <span className="text-red-400 font-medium text-[11px]" title="Backend'e ulaşılamıyor. 'npm run dev' backend'i otomatik başlatır; elle: cd backend && dotnet run --project src/AiTaskNotifier.Api">
                  API Çevrimdışı
                </span>
              </>
            ) : (
              <span className="text-slate-400 text-[11px]">Bağlanıyor...</span>
            )}
          </div>

          {/* Oturumlu kipte panel API anahtarı kullanmaz; kutu yalnızca anahtarlı kipte çıkar. */}
          {!loginRequired && (
            <button
              onClick={() => setIsKeyModalOpen(true)}
              className={`flex items-center gap-1.5 px-3 py-1.5 rounded-xl text-xs font-semibold border transition-all ${
                hasKey
                  ? 'bg-slate-800/80 border-slate-700 text-slate-300 hover:text-white hover:border-slate-600'
                  : 'bg-amber-500/10 border-amber-500/30 text-amber-400 hover:bg-amber-500/20'
              }`}
            >
              <Key className="w-3.5 h-3.5" />
              {hasKey ? 'API Key Ayarlı' : 'Key Girilmeli'}
            </button>
          )}

          {user && (
            <div className="flex items-center gap-2">
              <span className="hidden sm:block text-[11px] text-slate-400 max-w-[14rem] truncate" title={user.email}>
                {user.displayName}
              </span>
              <button
                onClick={() => void logout()}
                title="Çıkış yap"
                className="flex items-center gap-1.5 px-3 py-1.5 rounded-xl text-xs font-semibold border bg-slate-800/80 border-slate-700 text-slate-300 hover:text-white hover:border-slate-600 transition-all"
              >
                <LogOut className="w-3.5 h-3.5" />
                <span className="hidden sm:inline">Çıkış</span>
              </button>
            </div>
          )}
        </div>
      </header>

      <ApiKeyModal
        isOpen={isKeyModalOpen}
        onClose={() => setIsKeyModalOpen(false)}
        onSaved={() => {
          void checkBackend();
          void queryClient.invalidateQueries();
        }}
      />
    </>
  );
};
