import React, { createContext, useCallback, useContext, useEffect, useMemo, useState } from 'react';
import { api, ApiError, setUnauthorizedHandler } from './api-client';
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
interface AuthState {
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

const AuthContext = createContext<AuthState | null>(null);

export const AuthProvider: React.FC<{ children: React.ReactNode }> = ({ children }) => {
  const [isLoading, setIsLoading] = useState(true);
  const [loginRequired, setLoginRequired] = useState(false);
  const [registrationEnabled, setRegistrationEnabled] = useState(false);
  const [passwordResetEnabled, setPasswordResetEnabled] = useState(false);
  const [user, setUser] = useState<CurrentUser | null>(null);

  const refresh = useCallback(async () => {
    try {
      const status = await api.getAuthStatus();
      setLoginRequired(status.loginRequired);
      setRegistrationEnabled(status.registrationEnabled);
      setPasswordResetEnabled(status.passwordResetEnabled);

      // Oturum açık görünüyorsa kullanıcıyı da çekiyoruz; çerez geçerli ama kullanıcı
      // pasife alınmış olabilir, o durumda /me 401 döner ve giriş ekranına düşeriz.
      if (status.loginRequired && status.signedIn) {
        setUser(await api.getCurrentUser());
      } else {
        setUser(null);
      }
    } catch (error) {
      // Sunucuya ulaşılamıyorsa panel yine açılsın: mevcut çevrimdışı bandı devreye girer.
      // Giriş zorunluluğunu varsaymıyoruz, aksi hâlde backend kapalıyken panel kilitlenirdi.
      if (!(error instanceof ApiError) || error.status !== 401) {
        setLoginRequired(false);
      }

      // Sunucuya ulaşılamıyorsa kayıt ve sıfırlama bağlantıları gizlenir: açılan form
      // yalnızca ikinci bir hata üretirdi.
      setRegistrationEnabled(false);
      setPasswordResetEnabled(false);
      setUser(null);
    } finally {
      setIsLoading(false);
    }
  }, []);

  useEffect(() => {
    void refresh();
  }, [refresh]);

  const login = useCallback(async (email: string, password: string) => {
    const signedIn = await api.login(email, password);
    setLoginRequired(true);
    setUser(signedIn);
  }, []);

  const register = useCallback(async (email: string, password: string, displayName?: string) => {
    const created = await api.register(email, password, displayName);
    setLoginRequired(true);
    setUser(created);
  }, []);

  const logout = useCallback(async () => {
    try {
      await api.logout();
    } finally {
      setUser(null);
    }
  }, []);

  const onUnauthorized = useCallback(() => setUser(null), []);

  // Çerez süresi dolduğunda ya da sunucu tarafında oturum düştüğünde panel kendini
  // giriş ekranına atar; kullanıcı sayfayı yenilemek zorunda kalmaz.
  useEffect(() => {
    setUnauthorizedHandler(onUnauthorized);
    return () => setUnauthorizedHandler(null);
  }, [onUnauthorized]);

  const value = useMemo<AuthState>(
    () => ({
      isLoading,
      loginRequired,
      registrationEnabled,
      passwordResetEnabled,
      user,
      login,
      register,
      logout,
      onUnauthorized,
    }),
    [
      isLoading,
      loginRequired,
      registrationEnabled,
      passwordResetEnabled,
      user,
      login,
      register,
      logout,
      onUnauthorized,
    ],
  );

  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>;
};

export function useAuth(): AuthState {
  const context = useContext(AuthContext);

  if (!context) {
    throw new Error('useAuth yalnızca AuthProvider içinde kullanılabilir.');
  }

  return context;
}
