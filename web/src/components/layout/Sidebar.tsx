import React from 'react';
import { NavLink } from 'react-router-dom';
import { LayoutDashboard, ListTodo, Bell, Key, Settings, Sparkles, UsersRound } from 'lucide-react';
import { cn } from '@/lib/utils';
import { useAuth } from '@/lib/auth-context';

export const Sidebar: React.FC = () => {
  const { user } = useAuth();

  const navItems = [
    { to: '/', label: 'Kontrol Paneli', icon: LayoutDashboard },
    { to: '/tasks', label: 'Görevler', icon: ListTodo },
    { to: '/notifications', label: 'Bildirimler', icon: Bell },
    { to: '/api-keys', label: 'API Anahtarları', icon: Key },

    // Anahtar kipinde (yerel ve taşınabilir kurulum) hiç kullanıcı yoktur; menü
    // gösterilseydi açılan sayfa yalnızca 401 üretirdi.
    ...(user?.role === 'Admin'
      ? [{ to: '/users', label: 'Kullanıcılar', icon: UsersRound }]
      : []),

    { to: '/settings', label: 'Ayarlar', icon: Settings },
  ];

  return (
    <aside className="w-64 shrink-0 glass-panel border-r border-white/10 p-4 flex flex-col justify-between min-h-[calc(100vh-4rem)]">
      <div className="space-y-1">
        <p className="px-3 py-2 text-[11px] font-bold tracking-wider text-slate-500 uppercase">Navigasyon</p>
        {navItems.map((item) => {
          const Icon = item.icon;
          return (
            <NavLink
              key={item.to}
              to={item.to}
              className={({ isActive }) =>
                cn(
                  'flex items-center gap-3 px-3.5 py-2.5 rounded-xl text-sm font-medium transition-all group',
                  isActive
                    ? 'bg-blue-600/20 text-blue-400 border border-blue-500/30 shadow-md shadow-blue-500/10'
                    : 'text-slate-400 hover:text-slate-200 hover:bg-slate-800/40'
                )
              }
            >
              <Icon className="w-4 h-4 transition-transform group-hover:scale-110" />
              <span>{item.label}</span>
            </NavLink>
          );
        })}
      </div>

      <div className="p-4 rounded-2xl glass-card border border-white/5 space-y-2">
        <div className="flex items-center gap-2 text-blue-400 font-semibold text-xs">
          <Sparkles className="w-4 h-4" />
          <span>Claude Code Hook</span>
        </div>
        <p className="text-[11px] text-slate-400 leading-relaxed">
          Claude Code izin isterken veya görev bittiğinde ntfy üzerinden anında telefonunuza uyarı düşer.
        </p>
      </div>
    </aside>
  );
};
