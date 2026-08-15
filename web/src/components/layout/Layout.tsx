import React, { useState } from 'react';
import { Outlet } from 'react-router-dom';
import { Header } from './Header';
import { Sidebar } from './Sidebar';
import { ApiKeyModal } from '@/components/shared/ApiKeyModal';
import { hasApiKey } from '@/lib/api-client';
import { useAuth } from '@/lib/auth-context';
import { TaskStreamProvider } from '@/lib/task-stream-context';

export const Layout: React.FC = () => {
  const { loginRequired } = useAuth();

  // Anahtar yoksa her istek 401 döner; boş tablolarla uğraştırmak yerine baştan sorulur.
  // Geliştirmede .env.local'daki anahtar sayılır, bu kapı hiç görünmez.
  //
  // Oturumlu kipte anahtar hiç gerekmiyor: istekleri çerez imzalıyor. Bu kutuyu orada
  // göstermek kullanıcıyı, agent'lar için üretilmiş bir anahtarı panele yapıştırmaya
  // iterdi — panelin anahtara ihtiyacı yok.
  const [isKeyMissing, setIsKeyMissing] = useState(() => !hasApiKey());

  return (
    // Canlı akış tek bağlantıdır ve burada açılır: sayfa değiştikçe kopup yeniden
    // kurulmaması için Outlet'in üstünde duruyor.
    <TaskStreamProvider>
      <div className="min-h-screen bg-mesh flex flex-col font-sans antialiased text-slate-100">
        <Header />
        <div className="flex flex-1">
          <Sidebar />
          <main className="flex-1 p-6 md:p-8 max-w-7xl mx-auto w-full">
            <Outlet />
          </main>
        </div>

        <ApiKeyModal
          isOpen={isKeyMissing && !loginRequired}
          isDismissable={false}
          onClose={() => setIsKeyMissing(!hasApiKey())}
          onSaved={() => setIsKeyMissing(!hasApiKey())}
        />
      </div>
    </TaskStreamProvider>
  );
};
