import { SystemStatusBanner } from './components/SystemStatusBanner';
import './App.css';

function App() {
  return (
    <div className="app">
      <SystemStatusBanner />
      <header className="hero">
        <p className="eyebrow">Wellness retreat marketplace</p>
        <h1>SereniTrip</h1>
        <p className="lead">
          Browse curated retreats, book with confidence, and discover experiences matched to your
          wellness goals. Sprint 0 wires the customer site to the API gateway—catalog and booking
          flows arrive in later sprints.
        </p>
      </header>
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
    </div>
  );
}

export default App;
