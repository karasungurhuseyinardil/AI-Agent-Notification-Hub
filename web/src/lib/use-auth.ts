import { createContext, useContext } from 'react';
import type { CurrentUser } from './types';

/**
 * Panelin iki çalışma kipi var:
 *
 * - **Oturumlu** (`loginRequired`): sunucuda kullanıcı tanımlı. Panel giriş ekranı gösterir,
 *   istekler httpOnly çerezle imzalanır. Sunucuya açılan kurulumun kipi budur.
 * - **Anahtarlı**: hiç kullanıcı yok. Yerel ve taşınabilir kurulumda panel zaten yalnızca
 *   localhost'tan erişilebiliyor; giriş ekranı zorlamak yerine eski API anahtarı akışı korunur.
 *
 * Kipi sunucu söyler (`/api/auth/status`), istemci tahmin etmez.
 */
export interface AuthState {
  /** Durum sunucudan henüz gelmedi; hiçbir şeye karar verme. */
  isLoading: boolean;
  /** Sunucuda kullanıcı tanımlı mı. */
  loginRequired: boolean;
  /** Ziyaretçi kendi hesabını açabilir mi. */
  registrationEnabled: boolean;
  /** E-posta ile parola sıfırlama yapılandırılmış mı. */
  passwordResetEnabled: boolean;
  /** Oturum açmış kullanıcı; yoksa null. */
  user: CurrentUser | null;
  login: (email: string, password: string) => Promise<void>;
  register: (email: string, password: string, displayName?: string) => Promise<void>;
  logout: () => Promise<void>;
  /** 401 alan istekler oturumun düştüğünü bu yolla bildirir. */
  onUnauthorized: () => void;
}

export const AuthContext = createContext<AuthState | null>(null);

export function useAuth(): AuthState {
  const context = useContext(AuthContext);

  if (!context) {
    throw new Error('useAuth yalnızca AuthProvider içinde kullanılabilir.');
  }

  return context;
}
