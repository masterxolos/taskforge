import { createContext, useCallback, useContext, useEffect, useMemo, useState } from 'react';
import type { ReactNode } from 'react';
import * as authApi from '../api/auth';
import { clearAuth, getToken, setToken, USER_KEY } from '../api/client';
import type { AuthResponse, UserDto } from '../api/types';

interface AuthContextValue {
  user: UserDto | null;
  isAuthenticated: boolean;
  login: (email: string, password: string) => Promise<void>;
  register: (email: string, password: string, displayName: string) => Promise<void>;
  logout: () => void;
  /** Profil güncellemelerinden sonra kullanıcıyı hem state'te hem localStorage'da tazeler. */
  updateUser: (user: UserDto) => void;
}

const AuthContext = createContext<AuthContextValue | null>(null);

function readStoredUser(): UserDto | null {
  try {
    const raw = localStorage.getItem(USER_KEY);
    return raw ? (JSON.parse(raw) as UserDto) : null;
  } catch {
    return null;
  }
}

export function AuthProvider({ children }: { children: ReactNode }) {
  const [user, setUser] = useState<UserDto | null>(() => (getToken() ? readStoredUser() : null));

  // Keep stored user in sync if the token disappears (e.g. 401 interceptor).
  useEffect(() => {
    const onStorage = () => {
      if (!getToken()) setUser(null);
    };
    window.addEventListener('storage', onStorage);
    return () => window.removeEventListener('storage', onStorage);
  }, []);

  // Refresh the stored user from the server on mount (e.g. avatar changed elsewhere).
  useEffect(() => {
    if (!getToken()) return;
    let cancelled = false;
    authApi
      .getMe()
      .then((fresh) => {
        if (cancelled) return;
        try {
          localStorage.setItem(USER_KEY, JSON.stringify(fresh));
        } catch {
          // storage unavailable — state still updates
        }
        setUser(fresh);
      })
      .catch(() => {
        /* offline or expired token — keep stored copy */
      });
    return () => {
      cancelled = true;
    };
  }, []);

  const persist = useCallback((response: AuthResponse) => {
    // Token first so the interceptor can attach it to subsequent calls.
    setToken(response.token);
    localStorage.setItem(USER_KEY, JSON.stringify(response.user));
    setUser(response.user);
  }, []);

  const login = useCallback(
    async (email: string, password: string) => {
      const response = await authApi.login(email, password);
      persist(response);
    },
    [persist],
  );

  const register = useCallback(
    async (email: string, password: string, displayName: string) => {
      const response = await authApi.register(email, password, displayName);
      persist(response);
    },
    [persist],
  );

  const logout = useCallback(() => {
    clearAuth();
    setUser(null);
  }, []);

  const updateUser = useCallback((next: UserDto) => {
    try {
      localStorage.setItem(USER_KEY, JSON.stringify(next));
    } catch {
      // storage unavailable — state still updates
    }
    setUser(next);
  }, []);

  const value = useMemo<AuthContextValue>(
    () => ({ user, isAuthenticated: !!getToken() && !!user, login, register, logout, updateUser }),
    [user, login, register, logout, updateUser],
  );

  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>;
}

export function useAuth(): AuthContextValue {
  const ctx = useContext(AuthContext);
  if (!ctx) throw new Error('useAuth must be used within AuthProvider');
  return ctx;
}