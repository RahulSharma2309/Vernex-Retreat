import { Link, NavLink, Outlet, Route, Routes } from 'react-router-dom';
import { SystemStatusBanner } from './components/SystemStatusBanner';
import { useAuth } from './auth/AuthContext';
import { LoginPage } from './pages/LoginPage';
import { RegisterPage } from './pages/RegisterPage';
import { AccountPage } from './pages/AccountPage';
import { ForgotPasswordPage } from './pages/ForgotPasswordPage';
import { ResetPasswordPage } from './pages/ResetPasswordPage';
import './App.css';

function ShellLayout() {
  const { state, logout } = useAuth();
  const isAuthenticated = state.status === 'authenticated' && !!state.user;

  return (
    <div className="app">
      <SystemStatusBanner />
      <header className="hero">
        <p className="eyebrow">Wellness retreat marketplace</p>
        <h1>
          <Link to="/">Vernex Retreat</Link>
        </h1>
        <p className="lead">
          Browse curated retreats, book with confidence, and discover experiences matched to your
          wellness goals.
        </p>
        <nav className="nav">
          <NavLink to="/" end>
            Home
          </NavLink>
          {isAuthenticated ? (
            <>
              <NavLink to="/account">My account</NavLink>
              <button type="button" className="nav-logout" onClick={() => void logout()}>
                Logout
              </button>
            </>
          ) : (
            <>
              <NavLink to="/login">Login</NavLink>
              <NavLink to="/register">Register</NavLink>
            </>
          )}
        </nav>
      </header>
      <Outlet />
    </div>
  );
}

function HomePage() {
  return (
    <main className="cards">
      <article className="card">
        <h2>Customer site</h2>
        <p>Search retreats, book, pay, and complete your wellness questionnaire.</p>
      </article>
      <article className="card">
        <h2>Vendor panel</h2>
        <p>Manage retreats, sync availability, and track bookings and earnings.</p>
      </article>
      <article className="card">
        <h2>Admin panel</h2>
        <p>Approve vendors, configure commissions, and tune recommendation rules.</p>
      </article>
    </main>
  );
}

export function AppRouter() {
  return (
    <Routes>
      <Route path="/" element={<ShellLayout />}>
        <Route index element={<HomePage />} />
        <Route path="login" element={<LoginPage />} />
        <Route path="register" element={<RegisterPage />} />
        <Route path="account" element={<AccountPage />} />
        <Route path="forgot-password" element={<ForgotPasswordPage />} />
        <Route path="reset-password" element={<ResetPasswordPage />} />
      </Route>
    </Routes>
  );
}

