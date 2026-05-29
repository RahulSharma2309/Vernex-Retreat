import { type FormEvent, useState } from 'react';
import { Link, useSearchParams } from 'react-router-dom';
import { resetPassword } from '../api/auth';

export function ResetPasswordPage() {
  const [searchParams] = useSearchParams();
  const token = searchParams.get('token') ?? '';

  const [newPassword, setNewPassword] = useState('');
  const [confirmPassword, setConfirmPassword] = useState('');
  const [done, setDone] = useState(false);
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState<string | null>(null);

  async function handleSubmit(e: FormEvent) {
    e.preventDefault();
    setError(null);

    if (!/^(?=.*[a-z])(?=.*[A-Z])(?=.*\d)(?=.*[^A-Za-z\d]).{8,}$/.test(newPassword)) {
      setError('Password must be at least 8 characters and include uppercase, lowercase, digit, and special character.');
      return;
    }
    if (newPassword !== confirmPassword) {
      setError('Passwords do not match.');
      return;
    }

    setLoading(true);
    try {
      await resetPassword(token, newPassword);
      setDone(true);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Something went wrong.');
    } finally {
      setLoading(false);
    }
  }

  if (!token) {
    return (
      <main className="auth-main">
        <section className="auth-card">
          <h1>Invalid link</h1>
          <p>This reset link is missing a token. Please request a new one.</p>
          <p className="auth-footer"><Link to="/forgot-password">Forgot password</Link></p>
        </section>
      </main>
    );
  }

  if (done) {
    return (
      <main className="auth-main">
        <section className="auth-card">
          <h1>Password updated</h1>
          <p className="auth-subtitle">Your password has been reset. You can now sign in.</p>
          <p className="auth-footer"><Link to="/login">Sign in</Link></p>
        </section>
      </main>
    );
  }

  return (
    <main className="auth-main">
      <section className="auth-card">
        <h1>Set new password</h1>
        <form onSubmit={handleSubmit} className="auth-form">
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
              value={confirmPassword}
              onChange={(e) => setConfirmPassword(e.target.value)}
              required
            />
          </label>
          {error && <p className="auth-error">{error}</p>}
          <button type="submit" disabled={loading} className="btn-primary">
            {loading ? 'Saving…' : 'Reset password'}
          </button>
        </form>
      </section>
    </main>
  );
}
