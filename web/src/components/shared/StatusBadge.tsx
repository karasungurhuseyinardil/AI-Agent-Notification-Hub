import React from 'react';
import type { TaskRunStatus } from '@/lib/types';
import { cn } from '@/lib/utils';
import {
  CheckCircle2,
  XCircle,
  Clock,
  PlayCircle,
  PauseCircle,
  AlertTriangle,
  Loader2,
  Terminal,
  Hammer,
  CircleStop
} from 'lucide-react';

interface StatusBadgeProps {
  status: TaskRunStatus;
  /** Görev işini bitirdiği için değil, kullanıcı durdurduğu için mi kapandı. */
  interrupted?: boolean;
  className?: string;
}

export const StatusBadge: React.FC<StatusBadgeProps> = ({ status, interrupted, className }) => {
  // Kullanıcı durdurduğunda durum yine Succeeded'dır ama "Başarılı" demek yanıltıcı olur:
  // iş yarıda kesilmiştir. Bildirimdeki mor renkle aynı dili konuşuyoruz.
  if (interrupted && status === 'Succeeded') {
    return (
      <span
        className={cn(
          'inline-flex items-center gap-1.5 px-2.5 py-1 rounded-full text-xs font-semibold bg-violet-500/10 text-violet-400 border border-violet-500/20',
          className
        )}
      >
        <CircleStop className="w-3.5 h-3.5" />
        Durduruldu
      </span>
    );
  }

  switch (status) {
    case 'Succeeded':
      return (
        <span
          className={cn(
            'inline-flex items-center gap-1.5 px-2.5 py-1 rounded-full text-xs font-semibold bg-emerald-500/10 text-emerald-400 border border-emerald-500/20',
            className
          )}
        >
          <CheckCircle2 className="w-3.5 h-3.5" />
          Başarılı
        </span>
      );
    case 'Failed':
      return (
        <span
          className={cn(
            'inline-flex items-center gap-1.5 px-2.5 py-1 rounded-full text-xs font-semibold bg-red-500/10 text-red-400 border border-red-500/20',
            className
          )}
        >
          <XCircle className="w-3.5 h-3.5" />
          Hatalı
        </span>
      );
    case 'Running':
      return (
        <span
          className={cn(
            'inline-flex items-center gap-1.5 px-2.5 py-1 rounded-full text-xs font-semibold bg-blue-500/10 text-blue-400 border border-blue-500/20 animate-pulse',
            className
          )}
        >
          <Loader2 className="w-3.5 h-3.5 animate-spin" />
          Çalışıyor
        </span>
      );
    case 'BuildRunning':
      return (
        <span
          className={cn(
            'inline-flex items-center gap-1.5 px-2.5 py-1 rounded-full text-xs font-semibold bg-cyan-500/10 text-cyan-400 border border-cyan-500/20 animate-pulse',
            className
          )}
        >
          <Hammer className="w-3.5 h-3.5 animate-bounce" />
          Derleniyor
        </span>
      );
    case 'TestsRunning':
      return (
        <span
          className={cn(
            'inline-flex items-center gap-1.5 px-2.5 py-1 rounded-full text-xs font-semibold bg-purple-500/10 text-purple-400 border border-purple-500/20 animate-pulse',
            className
          )}
        >
          <Terminal className="w-3.5 h-3.5" />
          Testler Koşuyor
        </span>
      );
    case 'Waiting':
      return (
        <span
          className={cn(
            'inline-flex items-center gap-1.5 px-2.5 py-1 rounded-full text-xs font-semibold bg-amber-500/10 text-amber-400 border border-amber-500/20',
            className
          )}
        >
          <PauseCircle className="w-3.5 h-3.5" />
          Bekliyor
        </span>
      );
    case 'Pending':
      return (
        <span
          className={cn(
            'inline-flex items-center gap-1.5 px-2.5 py-1 rounded-full text-xs font-semibold bg-slate-500/10 text-slate-400 border border-slate-500/20',
            className
          )}
        >
          <PlayCircle className="w-3.5 h-3.5" />
          Sırada
        </span>
      );
    case 'TimedOut':
      return (
        <span
          className={cn(
            'inline-flex items-center gap-1.5 px-2.5 py-1 rounded-full text-xs font-semibold bg-orange-500/10 text-orange-400 border border-orange-500/20',
            className
          )}
        >
          <AlertTriangle className="w-3.5 h-3.5" />
          Zaman Aşımı
        </span>
      );
    case 'Cancelled':
      return (
        <span
          className={cn(
            'inline-flex items-center gap-1.5 px-2.5 py-1 rounded-full text-xs font-semibold bg-zinc-500/10 text-zinc-400 border border-zinc-500/20',
            className
          )}
        >
          <Clock className="w-3.5 h-3.5" />
          İptal Edildi
        </span>
      );
    default:
      return (
        <span className={cn('inline-flex items-center px-2 py-0.5 rounded text-xs bg-slate-800 text-slate-300', className)}>
          {status}
        </span>
      );
  }
};
