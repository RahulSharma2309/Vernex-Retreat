import {
  createContext,
  useCallback,
  useContext,
  useEffect,
  useMemo,
  useState,
  type ReactNode,
} from 'react';
import {
  ApiError,
  clearStoredSession,
  getMe,
  getStoredToken,
  getUserProfile,
  login as loginApi,
  logout as logoutApi,
  register as registerApi,
  type LoginRequest,
  type LoginResponse,
  type RegisterRequest,
  type UserDto,
} from '../api/auth';

// ── State machine ─────────────────────────────────────────────────────────────

type AuthState =
  | { status: 'idle'; user: null }
  | { status: 'loading'; user: UserDto | null }
  | { status: 'authenticated'; user: UserDto }
  | { status: 'error'; user: null; error: string };

type AuthContextValue = {
  state: AuthState;
  login: (data: LoginRequest) => Promise<LoginResponse>;
  register: (data: RegisterRequest) => Promise<void>;
  logout: () => Promise<void>;
};

const AuthContext = createContext<AuthContextValue | undefined>(undefined);

export function AuthProvider({ children }: { children: ReactNode }) {
  const [state, setState] = useState<AuthState>({ status: 'idle', user: null });

  /**
   * On mount: if we have a token, call GET /api/auth/me to validate.
   * If valid → fetch full user profile from User Service.
   * If invalid → clear storage, stay idle.
   */
  useEffect(() => {
    if (!getStoredToken()) return;

    setState({ status: 'loading', user: null });

    getMe()
      .then(async (me) => {
        if (!me) {
          setState({ status: 'idle', user: null });
          return;
        }
        try {
          const profile = await getUserProfile(me.userId);
          setState({ status: 'authenticated', user: profile });
        } catch {
          // /auth/me worked but profile fetch failed — still authenticated with basic info
          setState({
            status: 'authenticated',
            user: {
              id: me.userId,
              email: me.email,
              fullName: me.fullName,
              role: 'customer',
              status: 'active',
            },
          });
        }
      })
      .catch(() => {
        clearStoredSession();
        setState({ status: 'idle', user: null });
      });
  }, []);

  const login = useCallback(async (data: LoginRequest): Promise<LoginResponse> => {
    setState((prev) => ({ status: 'loading', user: prev.user }));
    try {
      const loginResp = await loginApi(data);
      // Fetch full profile
      try {
        const profile = await getUserProfile(loginResp.userId);
        setState({ status: 'authenticated', user: profile });
      } catch {
        setState({
          status: 'authenticated',
          user: {
            id: loginResp.userId,
            email: loginResp.email,
            fullName: '',
            role: 'customer',
            status: 'active',
          },
        });
      }
      return loginResp;
    } catch (err) {
      setState({ status: 'idle', user: null });
      throw err;
    }
  }, []);

  const register = useCallback(async (data: RegisterRequest): Promise<void> => {
    setState((prev) => ({ status: 'loading', user: prev.user }));
    try {
      const loginResp = await registerApi(data);
      try {
        const profile = await getUserProfile(loginResp.userId);
        setState({ status: 'authenticated', user: profile });
      } catch {
        setState({
          status: 'authenticated',
          user: {
            id: loginResp.userId,
            email: loginResp.email,
            fullName: data.fullName,
            role: 'customer',
            status: 'active',
          },
        });
      }
    } catch (err) {
      setState({ status: 'idle', user: null });
      throw err;
    }
  }, []);

  const logout = useCallback(async () => {
    setState((prev) => ({ status: 'loading', user: prev.user }));
    await logoutApi();
    setState({ status: 'idle', user: null });
  }, []);

  const value = useMemo<AuthContextValue>(
    () => ({ state, login, register, logout }),
    [state, login, register, logout],
  );

  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>;
}

export function useAuth(): AuthContextValue {
  const ctx = useContext(AuthContext);
  if (!ctx) throw new Error('useAuth must be used within AuthProvider');
  return ctx;
}

export { ApiError };
