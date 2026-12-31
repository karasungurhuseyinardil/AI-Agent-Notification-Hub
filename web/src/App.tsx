import { BrowserRouter, Routes, Route, Navigate } from 'react-router-dom';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { Loader2 } from 'lucide-react';
import { AuthProvider } from './lib/auth-context';
import { useAuth } from './lib/use-auth';
import { Login } from './pages/Login';
import { ResetPassword } from './pages/ResetPassword';
import { Layout } from './components/layout/Layout';
import { Dashboard } from './pages/Dashboard';
import { TaskList } from './pages/TaskList';
import { TaskDetail } from './pages/TaskDetail';
import { NotificationChannels } from './pages/NotificationChannels';
import { ApiKeys } from './pages/ApiKeys';
import { Users } from './pages/Users';
import { SettingsPage } from './pages/Settings';

const queryClient = new QueryClient({
  defaultOptions: {
    queries: {
      retry: 1,
      refetchOnWindowFocus: false,
    },
  },
});

/**
 * Oturum kapısı. Sunucu giriş istiyorsa ve oturum yoksa yönlendirici hiç kurulmaz —
 * korumalı sayfaların sorguları bu sayede hiç atılmaz, panel 401 yağmuruyla açılmaz.
 */
function AuthenticatedApp() {
  const { isLoading, loginRequired, user } = useAuth();

  if (isLoading) {
    return (
      <div className="min-h-screen bg-mesh flex items-center justify-center text-slate-400">
        <Loader2 className="w-6 h-6 animate-spin" />
      </div>
    );
  }

  // Sıfırlama sayfası oturum kapısının önünde duruyor: e-postadaki bağlantıya tıklayan
  // kişinin tanımı gereği çalışan bir parolası yok, giriş ekranına düşürmek onu çıkmaza
  // sokardı. Yol yönlendiriciden önce okunuyor, çünkü yönlendirici bu dalda hiç kurulmuyor.
  if (window.location.pathname === '/reset-password') {
    return <ResetPassword />;
  }

  if (loginRequired && !user) {
    return <Login />;
  }

  return (
    <BrowserRouter>
      <Routes>
        <Route path="/" element={<Layout />}>
          <Route index element={<Dashboard />} />
          <Route path="tasks" element={<TaskList />} />
          <Route path="tasks/:id" element={<TaskDetail />} />
          <Route path="notifications" element={<NotificationChannels />} />
          <Route path="api-keys" element={<ApiKeys />} />
          <Route
            path="users"
            element={user?.role === 'Admin' ? <Users /> : <Navigate to="/" replace />}
          />
          <Route path="settings" element={<SettingsPage />} />
          <Route path="*" element={<Dashboard />} />
        </Route>
      </Routes>
    </BrowserRouter>
  );
}

export function App() {
  return (
    <QueryClientProvider client={queryClient}>
      <AuthProvider>
        <AuthenticatedApp />
      </AuthProvider>
    </QueryClientProvider>
  );
}

export default App;
