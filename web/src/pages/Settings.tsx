import React, { useState } from 'react';
import { useQueryClient } from '@tanstack/react-query';
import { useStoredApiKey, setStoredApiKey, DEV_API_KEY } from '@/lib/api-client';
import { ApiKeyModal } from '@/components/shared/ApiKeyModal';
import { ChangePasswordCard } from '@/components/shared/ChangePasswordCard';
import { BackupCard } from '@/components/shared/BackupCard';
import { useAuth } from '@/lib/use-auth';
import { Key, Database, Terminal, Check, Copy, Eye, EyeOff } from 'lucide-react';

export const SettingsPage: React.FC = () => {
  const { loginRequired } = useAuth();
  const queryClient = useQueryClient();

  // Tarayıcı anahtarı ve sunucu bilgileri yalnızca anahtarlı kipte anlamlıdır. Oturumlu
  // kipte istekleri çerez imzalar: anahtar hiç okunmaz, kutu boş bir değer gösterir ve
  // kullanıcıyı agent'lar için üretilmiş bir anahtarı panele yapıştırmaya iterdi.
  // Sunucu kutusundaki adres de sabit yazılı; oturumlu kurulum localhost'ta değildir.
  const canSeeSystemInfo = !loginRequired;
  const [isModalOpen, setIsModalOpen] = useState(false);
  const apiKey = useStoredApiKey();
  // Anahtar bir paroladır: omuz üstünden okunmasın diye kapalı başlar.
  const [showKey, setShowKey] = useState(false);
  const [copiedKey, setCopiedKey] = useState(false);
  const [copiedSnippet, setCopiedSnippet] = useState(false);

  const handleClearKey = () => {
    if (confirm('Yerel olarak saklanan API Anahtarı silinecek. Emin misiniz?')) {
      setStoredApiKey('');
      void queryClient.invalidateQueries();
    }
  };

  const copyApiKey = () => {
    navigator.clipboard.writeText(apiKey);
    setCopiedKey(true);
    setTimeout(() => setCopiedKey(false), 2000);
  };

  const cliSnippet = `atn start "Refactor auth" --kind Refactor --project AcmeStore
dotnet test
if [ $? -eq 0 ]; then atn done; else atn fail "Testler başarısız"; fi`;

  const copySnippet = () => {
    navigator.clipboard.writeText(cliSnippet);
    setCopiedSnippet(true);
    setTimeout(() => setCopiedSnippet(false), 2000);
  };

  return (
    <div className="space-y-8 animate-in fade-in duration-300">
      <div>
        <h1 className="text-2xl font-black text-white tracking-tight">Sistem Ayarları</h1>
        <p className="text-xs text-slate-400 mt-1">İstemci yapılandırması ve entegrasyon kılavuzları</p>
      </div>

      <div className="grid grid-cols-1 md:grid-cols-2 gap-6">
        {/* Oturumlu kipte panel anahtar kullanmıyor; onun yerine hesap kutusu çıkar. */}
        {loginRequired && <ChangePasswordCard />}

        {/* API Key Box */}
        {canSeeSystemInfo && (
        <div className="p-6 rounded-2xl glass-panel space-y-4">
          <div className="flex items-center justify-between">
            <div className="flex items-center gap-3">
              <div className="p-2.5 rounded-xl bg-blue-500/10 text-blue-400 border border-blue-500/20">
                <Key className="w-5 h-5" />
              </div>
              <div>
                <h3 className="text-sm font-bold text-white">Tarayıcı API Anahtarı</h3>
                <p className="text-xs text-slate-400">LocalStorage üzerinde tutulan aktif anahtar</p>
              </div>
            </div>

            <button
              onClick={() => setShowKey(!showKey)}
              className="text-xs text-slate-400 hover:text-white flex items-center gap-1"
            >
              {showKey ? <EyeOff className="w-4 h-4" /> : <Eye className="w-4 h-4" />}
            </button>
          </div>

          <div className="p-3.5 rounded-xl bg-slate-900/80 border border-slate-800 font-mono text-xs text-blue-300 flex items-center justify-between">
            <span>{showKey ? apiKey : '••••••••••••••••••••••••'}</span>
            <button
              onClick={copyApiKey}
              className="px-2 py-1 rounded bg-slate-800 hover:bg-slate-700 text-slate-300 text-[11px] font-mono flex items-center gap-1 shrink-0 ml-2"
            >
              {copiedKey ? <Check className="w-3.5 h-3.5 text-emerald-400" /> : <Copy className="w-3.5 h-3.5" />}
              {copiedKey ? 'Kopyalandı' : 'Kopyala'}
            </button>
          </div>

          <div className="flex items-center gap-3 pt-2">
            <button
              onClick={() => setIsModalOpen(true)}
              className="px-4 py-2 rounded-xl bg-blue-600 hover:bg-blue-500 text-white text-xs font-semibold shadow-lg shadow-blue-600/25 transition-all"
            >
              Anahtarı Değiştir
            </button>
            {/* Geliştirme anahtarı yalnızca .env.local tanımlıysa vardır. */}
            {DEV_API_KEY && (
              <button
                onClick={() => {
                  setStoredApiKey(DEV_API_KEY);
                  void queryClient.invalidateQueries();
                }}
                className="px-4 py-2 rounded-xl glass-card text-xs font-semibold text-emerald-400 hover:text-emerald-300 transition-colors"
              >
                Dev Key Yükle
              </button>
            )}
            {apiKey !== DEV_API_KEY && (
              <button
                onClick={handleClearKey}
                className="px-4 py-2 rounded-xl glass-card text-xs font-semibold text-red-400 hover:text-red-300 transition-colors"
              >
                Sıfırla
              </button>
            )}
          </div>
        </div>
        )}

        {/* Backend Info Box */}
        {canSeeSystemInfo && (
        <div className="p-6 rounded-2xl glass-panel space-y-4 text-xs">
          <div className="flex items-center gap-3">
            <div className="p-2.5 rounded-xl bg-purple-500/10 text-purple-400 border border-purple-500/20">
              <Database className="w-5 h-5" />
            </div>
            <div>
              <h3 className="text-sm font-bold text-white">Backend Veritabanı & Sunucu</h3>
              <p className="text-xs text-slate-400">ASP.NET Core Clean Architecture Servisi</p>
            </div>
          </div>

          <div className="space-y-2.5 divide-y divide-white/5">
            <div className="flex justify-between py-1.5 text-slate-400">
              <span>API Taban Adresi:</span>
              <span className="font-mono text-blue-400">http://localhost:5130</span>
            </div>
            {DEV_API_KEY && (
              <div className="flex justify-between py-1.5 text-slate-400">
                <span>Geliştirme Anahtarı (.env.local):</span>
                <span className="font-mono text-emerald-400 font-bold">{DEV_API_KEY}</span>
              </div>
            )}
            <div className="flex justify-between py-1.5 text-slate-400">
              <span>Swagger UI:</span>
              <a
                href="http://localhost:5130/swagger"
                target="_blank"
                rel="noreferrer"
                className="font-mono text-blue-400 underline hover:text-blue-300"
              >
                /swagger
              </a>
            </div>
          </div>
        </div>
        )}

        <BackupCard />
      </div>

      {/* Integration Helper Box */}
      <div className="p-6 rounded-2xl glass-panel space-y-4">
        <div className="flex items-center justify-between">
          <div className="flex items-center gap-3">
            <div className="p-2.5 rounded-xl bg-emerald-500/10 text-emerald-400 border border-emerald-500/20">
              <Terminal className="w-5 h-5" />
            </div>
            <div>
              <h3 className="text-sm font-bold text-white">CLI (`atn`) Sarmalama Örneği</h3>
              <p className="text-xs text-slate-400">Uzun süren komutlarınızı terminalden bildirimli çalıştırmak için</p>
            </div>
          </div>

          <button
            onClick={copySnippet}
            className="flex items-center gap-1.5 px-3 py-1.5 rounded-xl glass-card text-xs font-semibold text-slate-300 hover:text-white"
          >
            {copiedSnippet ? <Check className="w-3.5 h-3.5 text-emerald-400" /> : <Copy className="w-3.5 h-3.5" />}
            {copiedSnippet ? 'Kopyalandı' : 'Kodu Kopyala'}
          </button>
        </div>

        <pre className="p-4 rounded-xl bg-black/80 border border-slate-800 font-mono text-xs text-emerald-400 overflow-x-auto">
          {cliSnippet}
        </pre>
      </div>

      <ApiKeyModal
        isOpen={isModalOpen}
        onClose={() => setIsModalOpen(false)}
        onSaved={() => void queryClient.invalidateQueries()}
      />
    </div>
  );
};
