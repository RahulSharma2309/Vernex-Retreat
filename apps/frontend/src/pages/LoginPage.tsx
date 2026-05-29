import { type FormEvent, useState } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import { ApiError } from '../api/auth';
import { useAuth } from '../auth/AuthContext';

export function LoginPage() {
  const { state, login } = useAuth();
  const navigate = useNavigate();
  const [email, setEmail] = useState('');
  const [password, setPassword] = useState('');
  const [error, setError] = useState<string | null>(null);

  const isSubmitting = state.status === 'loading';

  async function handleSubmit(e: FormEvent) {
    e.preventDefault();
    setError(null);
    try {
      await login({ email, password });
      navigate('/account');
    } catch (err) {
      if (err instanceof ApiError) {
        if (err.isNotFound) {
          // USER_NOT_FOUND — redirect to register with email pre-filled
          navigate(`/register?email=${encodeURIComponent(email)}`);
          return;
        }
        if (err.isUnauthorized) {
          setError('Incorrect password. Please try again.');
          return;
        }
      }
      setError(err instanceof Error ? err.message : 'Login failed. Please try again.');
    }
  }

  return (
    <main className="auth-main">
      <section className="auth-card">
        <h1>Sign in</h1>
        <p className="auth-subtitle">Welcome back to Vernex Retreat.</p>
        <form onSubmit={handleSubmit} className="auth-form">
          <label>
            <span>Email</span>
            <input
              type="email"
              autoComplete="email"
              value={email}
              onChange={(e) => setEmail(e.target.value)}
              required
            />
          </label>
          <label>
            <span>Password</span>
            <input
              type="password"
              autoComplete="current-password"
              value={password}
              onChange={(e) => setPassword(e.target.value)}
              required
            />
          </label>
          {error && <p className="auth-error">{error}</p>}
          <button type="submit" disabled={isSubmitting} className="btn-primary">
            {isSubmitting ? 'Signing in…' : 'Sign in'}
          </button>
        </form>
        <p className="auth-footer">
          <Link to="/forgot-password">Forgot password?</Link>
        </p>
        <p className="auth-footer">
          New here? <Link to="/register">Create an account</Link>
        </p>
      </section>
    </main>
  );
}
