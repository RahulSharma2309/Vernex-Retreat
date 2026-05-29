/**
 * Auth API client — matches the exact spec shapes:
 *
 * POST /api/auth/register → 201 { id, email, fullName }
 * POST /api/auth/login    → 200 { token, expiresIn, userId, email }
 * GET  /api/auth/me       → 200 { userId, email, fullName }  (validates token on page load)
 *
 * localStorage keys: 'vernex.token' and 'vernex.userId'  (separate, per spec)
 */

// ── Types ──────────────────────────────────────────────────────────────────────

export type LoginResponse = {
  token: string;
  expiresIn: number; // seconds
  userId: string;
  email: string;
};

export type RegisterResponse = {
  id: string;
  email: string;
  fullName: string;
};

export type AuthMeResponse = {
  userId: string;
  email: string;
  fullName: string;
};

export type RegisterRequest = {
  fullName: string;
  email: string;
  phoneNumber: string;
  password: string;
  confirmPassword: string;
  address?: string;
};

export type LoginRequest = {
  email: string;
  password: string;
};

export type UserDto = {
  id: string;
  email: string;
  fullName: string;
  phone?: string | null;
  address?: string | null;
  role: string;
  status: string;
};

// ── Storage helpers ────────────────────────────────────────────────────────────

const TOKEN_KEY = 'vernex.token';
const USER_ID_KEY = 'vernex.userId';

export function getStoredToken(): string | null {
  return window.localStorage.getItem(TOKEN_KEY);
}

export function getStoredUserId(): string | null {
  return window.localStorage.getItem(USER_ID_KEY);
}

export function setStoredSession(token: string, userId: string): void {
  window.localStorage.setItem(TOKEN_KEY, token);
  window.localStorage.setItem(USER_ID_KEY, userId);
}

export function clearStoredSession(): void {
  window.localStorage.removeItem(TOKEN_KEY);
  window.localStorage.removeItem(USER_ID_KEY);
}

export function getAuthHeaders(): HeadersInit {
  const token = getStoredToken();
  if (!token) return {};
  return { Authorization: `Bearer ${token}` };
}

// ── Fetch helpers ──────────────────────────────────────────────────────────────

async function postJson<T>(path: string, body: unknown): Promise<{ status: number; data: T }> {
  const response = await fetch(path, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify(body),
  });

  if (!response.ok) {
    let message = `Request failed (${response.status})`;
    try {
      const json = await response.json();
      message = json?.error ?? json?.message ?? JSON.stringify(json) ?? message;
    } catch {
      // ignore parse error
    }
    const err = new ApiError(message, response.status);
    throw err;
  }

  const data = (await response.json()) as T;
  return { status: response.status, data };
}

async function getJson<T>(path: string, headers?: HeadersInit): Promise<T> {
  const response = await fetch(path, { headers });
  if (!response.ok) {
    throw new ApiError(`Request failed (${response.status})`, response.status);
  }
  return (await response.json()) as T;
}

// ── Exported API functions ─────────────────────────────────────────────────────

/**
 * Register a new account.
 * On success: auto-logs in (calls login()), stores token + userId, returns full session.
 */
export async function register(request: RegisterRequest): Promise<LoginResponse> {
  // Step 1: Register → 201 { id, email, fullName }
  const { data: _reg } = await postJson<RegisterResponse>('/api/auth/register', {
    FullName: request.fullName,
    Email: request.email,
    PhoneNumber: request.phoneNumber,
    Password: request.password,
    ConfirmPassword: request.confirmPassword,
    Address: request.address ?? null,
  });

  // Step 2: Auto-login
  return login({ email: request.email, password: request.password });
}

/**
 * Login.
 * On 404 → USER_NOT_FOUND (email doesn't exist) → caller should redirect to register.
 * On 401 → bad password.
 */
export async function login(request: LoginRequest): Promise<LoginResponse> {
  const { data } = await postJson<LoginResponse>('/api/auth/login', {
    Email: request.email,
    Password: request.password,
  });
  setStoredSession(data.token, data.userId);
  return data;
}

/**
 * Validate token on page load. Returns user info if token is valid, null otherwise.
 */
export async function getMe(): Promise<AuthMeResponse | null> {
  const token = getStoredToken();
  if (!token) return null;
  try {
    return await getJson<AuthMeResponse>('/api/auth/me', { Authorization: `Bearer ${token}` });
  } catch {
    clearStoredSession();
    return null;
  }
}

/**
 * Get full user profile from User Service (after login).
 */
export async function getUserProfile(userId: string): Promise<UserDto> {
  return getJson<UserDto>(`/api/users/by-userid/${userId}`, getAuthHeaders());
}

export async function logout(): Promise<void> {
  try {
    const token = getStoredToken();
    if (token) {
      await fetch('/api/auth/logout', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json', Authorization: `Bearer ${token}` },
        body: JSON.stringify({}),
      });
    }
  } catch {
    // best-effort
  } finally {
    clearStoredSession();
  }
}

/**
 * Change password for a logged-in user (old password + new password).
 */
export async function changePassword(
  currentPassword: string,
  newPassword: string,
  confirmNewPassword: string,
): Promise<string> {
  const token = getStoredToken();
  if (!token) throw new ApiError('Not authenticated', 401);

  const response = await fetch('/api/auth/change-password', {
    method: 'POST',
    headers: {
      'Content-Type': 'application/json',
      Authorization: `Bearer ${token}`,
    },
    body: JSON.stringify({
      CurrentPassword: currentPassword,
      NewPassword: newPassword,
      ConfirmNewPassword: confirmNewPassword,
    }),
  });

  if (!response.ok) {
    let message = `Request failed (${response.status})`;
    try {
      const json = await response.json();
      message = json?.error ?? (json?.errors as string[])?.join(' ') ?? message;
    } catch { /* ignore */ }
    throw new ApiError(message, response.status);
  }

  const data = (await response.json()) as { message: string };
  return data.message;
}

export async function forgotPassword(email: string): Promise<string> {
  const { data } = await postJson<{ message: string }>('/api/auth/forgot-password', { Email: email });
  return data.message;
}

export async function resetPassword(token: string, newPassword: string): Promise<string> {
  const { data } = await postJson<{ message: string }>('/api/auth/reset-password', {
    Token: token,
    NewPassword: newPassword,
  });
  return data.message;
}

// ── Error class ───────────────────────────────────────────────────────────────

export class ApiError extends Error {
  readonly statusCode: number;

  constructor(message: string, statusCode: number) {
    super(message);
    this.name = 'ApiError';
    this.statusCode = statusCode;
  }

  get isNotFound() { return this.statusCode === 404; }
  get isUnauthorized() { return this.statusCode === 401; }
  get isConflict() { return this.statusCode === 409; }
  get isServerError() { return this.statusCode >= 500; }
}
