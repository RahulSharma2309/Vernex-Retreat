// Relative /api uses Vite proxy (dev) or nginx proxy (Docker) — same origin as the page.
const apiBaseUrl = import.meta.env.VITE_API_BASE_URL ?? '/api';

export type HealthResponse = {
  status: string;
  version: string;
  time: string;
};

export type MetaResponse = {
  environment: string;
  build: string;
  commit: string;
};

async function getJson<T>(path: string): Promise<T> {
  const response = await fetch(`${apiBaseUrl}${path}`);
  if (!response.ok) {
    throw new Error(`API ${path} failed (${response.status})`);
  }
  return response.json() as Promise<T>;
}

export function fetchHealth(): Promise<HealthResponse> {
  return getJson<HealthResponse>('/health');
}

export function fetchMeta(): Promise<MetaResponse> {
  return getJson<MetaResponse>('/meta');
}

export function getApiBaseUrl(): string {
  return apiBaseUrl;
}
