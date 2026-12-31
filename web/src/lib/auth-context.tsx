import React, { useCallback, useEffect, useMemo, useState } from 'react';
import { useQueryClient } from '@tanstack/react-query';
import { api, ApiError, setAuthMode, setUnauthorizedHandler } from './api-client';
import { AuthContext, type AuthState } from './use-auth';
import type { CurrentUser } from './types';

export const AuthProvider: React.FC<{ children: React.ReactNode }> = ({ children }) => {
  const queryClient = useQueryClient();
  const [isLoading, setIsLoading] = useState(true);
  const [loginRequired, setLoginRequired] = useState(false);
  const [registrationEnabled, setRegistrationEnabled] = useState(false);
  const [passwordResetEnabled, setPasswordResetEnabled] = useState(false);
  const [user, setUser] = useState<CurrentUser | null>(null);

  const refresh = useCallback(async () => {
    try {
      const status = await api.getAuthStatus();
      setAuthMode(status.loginRequired ? 'session' : 'api-key');
      setLoginRequired(status.loginRequired);
      setRegistrationEnabled(status.registrationEnabled);
      setPasswordResetEnabled(status.passwordResetEnabled);

      // Oturum açık görünüyorsa kullanıcıyı da çekiyoruz; çerez geçerli ama kullanıcı
      // pasife alınmış olabilir, o durumda /me 401 döner ve giriş ekranına düşeriz.
      // Bu hata kayıt/sıfırlama bayraklarını silmemeli: sunucu erişilebilir durumda.
      if (status.loginRequired && status.signedIn) {
        try {
          setUser(await api.getCurrentUser());
        } catch (meError) {
          if (meError instanceof ApiError && meError.status === 401) {
            setUser(null);
          } else {
            throw meError;
          }
        }
      } else {
        setUser(null);
      }
    } catch (error) {
      // Sunucuya ulaşılamıyorsa panel yine açılsın: mevcut çevrimdışı bandı devreye girer.
      // Giriş zorunluluğunu varsaymıyoruz, aksi hâlde backend kapalıyken panel kilitlenirdi.
      if (!(error instanceof ApiError) || error.status !== 401) {
        setAuthMode('api-key');
        setLoginRequired(false);
        setRegistrationEnabled(false);
        setPasswordResetEnabled(false);
      }

      setUser(null);
    } finally {
      setIsLoading(false);
    }
  }, []);

  useEffect(() => {
    void refresh();
  }, [refresh]);

  const login = useCallback(
    async (email: string, password: string) => {
      const signedIn = await api.login(email, password);
      // Önceki kullanıcının önbellekte kalan verileri yeni oturuma sızmasın.
      queryClient.clear();
      setAuthMode('session');
      setLoginRequired(true);
      setUser(signedIn);
    },
    [queryClient],
  );

  const register = useCallback(
    async (email: string, password: string, displayName?: string) => {
      const created = await api.register(email, password, displayName);
      queryClient.clear();
      setAuthMode('session');
      setLoginRequired(true);
      setUser(created);
    },
    [queryClient],
  );

  const logout = useCallback(async () => {
    try {
      await api.logout();
    } finally {
      queryClient.clear();
      setUser(null);
    }
  }, [queryClient]);

  const onUnauthorized = useCallback(() => {
    queryClient.clear();
    setUser(null);
  }, [queryClient]);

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
