import React from 'react';
import { Outlet } from 'react-router-dom';
import { useQueryClient } from '@tanstack/react-query';
import { Header } from './Header';
import { Sidebar } from './Sidebar';
import { ApiKeyModal } from '@/components/shared/ApiKeyModal';
import { useStoredApiKey } from '@/lib/api-client';
import { useAuth } from '@/lib/use-auth';
import { TaskStreamProvider } from '@/lib/task-stream-context';

export const Layout: React.FC = () => {
  const { loginRequired } = useAuth();
  const queryClient = useQueryClient();
  const storedKey = useStoredApiKey();

  // Anahtar yoksa her istek 401 döner; boş tablolarla uğraştırmak yerine baştan sorulur.
  // Geliştirmede .env.local'daki anahtar sayılır, bu kapı hiç görünmez.
  //
  // Oturumlu kipte anahtar hiç gerekmiyor: istekleri çerez imzalıyor. Bu kutuyu orada
  // göstermek kullanıcıyı, agent'lar için üretilmiş bir anahtarı panele yapıştırmaya
  // iterdi — panelin anahtara ihtiyacı yok.
  const needsKey = !loginRequired && !storedKey;

  const handleKeySaved = () => {
    void queryClient.invalidateQueries();
  };

  return (
    // Canlı akış tek bağlantıdır ve burada açılır: sayfa değiştikçe kopup yeniden
    // kurulmaması için Outlet'in üstünde duruyor.
    <TaskStreamProvider>
      <div className="min-h-screen bg-mesh flex flex-col font-sans antialiased text-slate-100">
        <Header />
        <div className="flex flex-1">
          <Sidebar />
          <main className="min-w-0 flex-1 p-6 md:p-8 max-w-7xl mx-auto w-full">
            {!needsKey && <Outlet />}
          </main>
        </div>

        <ApiKeyModal
          isOpen={needsKey}
          isDismissable={false}
          onClose={() => {}}
          onSaved={handleKeySaved}
        />
      </div>
    </TaskStreamProvider>
  );
};
