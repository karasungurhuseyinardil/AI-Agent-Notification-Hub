import { type ClassValue, clsx } from 'clsx';
import { twMerge } from 'tailwind-merge';
import { formatDistanceToNow, format } from 'date-fns';
import { tr } from 'date-fns/locale';

export function cn(...inputs: ClassValue[]) {
  return twMerge(clsx(inputs));
}

export function formatDuration(durationMs?: number | null): string {
  if (!durationMs && durationMs !== 0) return '-';
  if (durationMs < 1000) return `${durationMs}ms`;
  const seconds = Math.floor(durationMs / 1000);
  if (seconds < 60) return `${seconds}s`;
  const minutes = Math.floor(seconds / 60);
  const remainingSeconds = seconds % 60;
  if (minutes < 60) return `${minutes}m ${remainingSeconds}s`;
  const hours = Math.floor(minutes / 60);
  const remainingMinutes = minutes % 60;
  return `${hours}h ${remainingMinutes}m`;
}

export function formatDate(dateString?: string | null): string {
  if (!dateString) return '-';
  try {
    return format(new Date(dateString), 'dd MMM yyyy HH:mm:ss', { locale: tr });
  } catch {
    return dateString;
  }
}

export function formatTime(dateString?: string | null): string {
  if (!dateString) return '-';
  try {
    return format(new Date(dateString), 'HH:mm:ss', { locale: tr });
  } catch {
    return dateString;
  }
}

export function formatRelativeTime(dateString?: string | null): string {
  if (!dateString) return '-';
  try {
    return formatDistanceToNow(new Date(dateString), { addSuffix: true, locale: tr });
  } catch {
    return dateString;
  }
}

export function formatTokens(tokens?: number | null): string {
  if (tokens === null || tokens === undefined) return '-';
  if (tokens >= 1000000) return `${(tokens / 1000000).toFixed(1)}M`;
  if (tokens >= 1000) return `${(tokens / 1000).toFixed(1)}k`;
  return tokens.toString();
}

export function formatCurrency(amount?: number | null): string {
  if (amount === null || amount === undefined) return '-';

  // Tek görevin maliyeti kuruşun altında kalabiliyor; iki haneyle gösterilseydi
  // "$0.00" yazardı. Toplamlar ise dört haneyle gereksiz uzuyor.
  if (amount > 0 && amount < 0.01) return `$${amount.toFixed(4)}`;
  if (amount < 10) return `$${amount.toFixed(3)}`;
  return `$${amount.toFixed(2)}`;
}
