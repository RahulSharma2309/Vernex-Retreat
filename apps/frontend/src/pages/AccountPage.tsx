import { type FormEvent, useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { changePassword } from '../api/auth';
import { ApiError } from '../api/auth';
import { useAuth } from '../auth/AuthContext';

export function AccountPage() {
  const { state, logout } = useAuth();
  const navigate = useNavigate();

  // Change-password form state
  const [currentPassword, setCurrentPassword] = useState('');
  const [newPassword, setNewPassword] = useState('');
  const [confirmNewPassword, setConfirmNewPassword] = useState('');
  const [pwLoading, setPwLoading] = useState(false);
  const [pwError, setPwError] = useState<string | null>(null);
  const [pwSuccess, setPwSuccess] = useState<string | null>(null);

  async function handleChangePassword(e: FormEvent) {
    e.preventDefault();
    setPwError(null);
    setPwSuccess(null);

    if (newPassword !== confirmNewPassword) {
      setPwError('New passwords do not match.');
      return;
    }

    setPwLoading(true);
    try {
      const msg = await changePassword(currentPassword, newPassword, confirmNewPassword);
      setPwSuccess(msg);
      setCurrentPassword('');
      setNewPassword('');
      setConfirmNewPassword('');
    } catch (err) {
      if (err instanceof ApiError) {
        setPwError(err.message);
      } else {
        setPwError('Something went wrong. Please try again.');
      }
    } finally {
      setPwLoading(false);
    }
  }

  async function handleLogout() {
    await logout();
    navigate('/');
  }

  if (state.status === 'loading') {
    return (
      <main className="auth-main">
        <section className="auth-card">
          <p>Loading your account...</p>
        </section>
      </main>
    );
  }

  if (state.status !== 'authenticated' || !state.user) {
    return (
      <main className="auth-main">
        <section className="auth-card">
          <h1>My Account</h1>
          <p className="auth-subtitle">You are not signed in.</p>
          <p>
            <a href="/login">Sign in</a> or <a href="/register">create an account</a>.
          </p>
        </section>
      </main>
    );
  }

  const user = state.user;

  return (
    <main className="auth-main">

      {/* ── Profile card ─────────────────────────────────── */}
      <section className="auth-card">
        <h1>My Account</h1>
        <dl className="account-details">
          <div><dt>Name</dt><dd>{user.fullName || '—'}</dd></div>
          <div><dt>Email</dt><dd>{user.email}</dd></div>
          {user.phone   && <div><dt>Phone</dt>  <dd>{user.phone}</dd></div>}
          {user.address && <div><dt>Address</dt><dd>{user.address}</dd></div>}
          <div><dt>Role</dt>  <dd>{user.role}</dd></div>
          <div><dt>Status</dt><dd>{user.status}</dd></div>
        </dl>
        <button onClick={handleLogout} className="btn-secondary" style={{ marginTop: '1.5rem' }}>
          Sign out
        </button>
      </section>

      {/* ── Change password card ──────────────────────────── */}
      <section className="auth-card" style={{ marginTop: '1.5rem' }}>
        <h2 style={{ marginTop: 0 }}>Change password</h2>
        <p className="auth-subtitle">Enter your current password and choose a new one.</p>
        <form onSubmit={handleChangePassword} className="auth-form">
          <label>
            <span>Current password</span>
            <input
              type="password"
              autoComplete="current-password"
              value={currentPassword}
              onChange={(e) => setCurrentPassword(e.target.value)}
              required
            />
          </label>
          <label>
            <span>New password</span>
            <input
              type="password"
              autoComplete="new-password"
              value={newPassword}
              onChange={(e) => setNewPassword(e.target.value)}
              required
            />
          </label>
          <label>
            <span>Confirm new password</span>
            <input
              type="password"
              autoComplete="new-password"
              value={confirmNewPassword}
              onChange={(e) => setConfirmNewPassword(e.target.value)}
              required
            />
          </label>
          {pwError   && <p className="auth-error">{pwError}</p>}
          {pwSuccess && <p className="auth-success">{pwSuccess}</p>}
          <button type="submit" disabled={pwLoading} className="btn-primary">
            {pwLoading ? 'Saving...' : 'Change password'}
          </button>
        </form>
      </section>

    </main>
  );
}
