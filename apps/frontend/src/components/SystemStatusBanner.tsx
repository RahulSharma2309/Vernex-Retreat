import { useEffect, useState } from 'react';
import { fetchHealth, fetchMeta, type HealthResponse, type MetaResponse } from '../api/client';
import './SystemStatusBanner.css';

type StatusState =
  | { kind: 'loading' }
  | { kind: 'ok'; health: HealthResponse; meta: MetaResponse }
  | { kind: 'error'; message: string };

export function SystemStatusBanner() {
  const [state, setState] = useState<StatusState>({ kind: 'loading' });

  useEffect(() => {
    let cancelled = false;

    async function load() {
      try {
        const [health, meta] = await Promise.all([fetchHealth(), fetchMeta()]);
        if (!cancelled) {
          setState({ kind: 'ok', health, meta });
        }
      } catch (err) {
        if (!cancelled) {
          const message = err instanceof Error ? err.message : 'Unable to reach API gateway';
          setState({ kind: 'error', message });
        }
      }
    }

    void load();
    return () => {
      cancelled = true;
    };
  }, []);

  if (state.kind === 'loading') {
    return (
      <aside className="system-status system-status--loading" role="status" aria-live="polite">
        Checking system status…
      </aside>
    );
  }

  if (state.kind === 'error') {
    return (
      <aside className="system-status system-status--error" role="alert">
        <strong>System unavailable</strong>
        <span>{state.message}</span>
      </aside>
    );
  }

  const healthy = state.health.status.toLowerCase() === 'ok';

  return (
    <aside
      className={`system-status ${healthy ? 'system-status--ok' : 'system-status--warn'}`}
      role="status"
      aria-live="polite"
    >
      <strong>{healthy ? 'System Healthy' : `Status: ${state.health.status}`}</strong>
      <span>
        Environment: <em>{state.meta.environment}</em> · Gateway v{state.health.version} · Build{' '}
        {state.meta.build}
      </span>
    </aside>
  );
}
