import React, { useState } from 'react';
import { Outlet } from 'react-router-dom';
import { Header } from './Header';
import { Sidebar } from './Sidebar';
import { ApiKeyModal } from '@/components/shared/ApiKeyModal';
import { hasApiKey } from '@/lib/api-client';

export const Layout: React.FC = () => {
  // Anahtar yoksa her istek 401 döner; boş tablolarla uğraştırmak yerine baştan sorulur.
  // Geliştirmede .env.local'daki anahtar sayılır, bu kapı hiç görünmez.
  const [isKeyMissing, setIsKeyMissing] = useState(() => !hasApiKey());

  return (
    <div className="min-h-screen bg-mesh flex flex-col font-sans antialiased text-slate-100">
      <Header />
      <div className="flex flex-1">
        <Sidebar />
        <main className="flex-1 p-6 md:p-8 max-w-7xl mx-auto w-full">
          <Outlet />
        </main>
      </div>

      <ApiKeyModal
        isOpen={isKeyMissing}
        isDismissable={false}
        onClose={() => setIsKeyMissing(!hasApiKey())}
        onSaved={() => setIsKeyMissing(!hasApiKey())}
      />
    </div>
  );
};
