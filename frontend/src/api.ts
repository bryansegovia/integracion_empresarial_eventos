import { tr, translate as tLabel } from "./language";
import { QueryClient, useQuery } from "@tanstack/react-query";
export const cache = new QueryClient({
  defaultOptions: { queries: { retry: false, refetchInterval: 15000 } },
});
export type Session = {
  visit?: string;
  expires?: string;
  token: string;
  role: string;
  username: string;
};
export let session: Session | undefined;
let pending: Promise<void> | undefined;
export function setSession(value?: Session) {
  session = value;
  if (!value) cache.clear();
  window.dispatchEvent(new Event("session"));
}
export function refresh() {
  pending ??= request<Session>("auth/refresh", {})
    .then(setSession)
    .catch(() => setSession())
    .finally(() => {
      pending = undefined;
    });
  return pending;
}
export async function request<T>(
  url: string,
  data?: unknown,
  method = data === undefined ? "GET" : "POST",
  retry = true,
): Promise<T> {
  const response = await fetch(`/api/v1/${url}`, {
    method,
    headers: {
      "Content-Type": "application/json",
      "X-Panel": "1",
      ...(session ? { Authorization: `Bearer ${session.token}` } : {}),
    },
    body: JSON.stringify(data),
  });
  if (response.status === 401 && retry && !url.startsWith("auth/")) {
    await refresh();
    if (session) return request(url, data, method, false);
  }
  if (!response.ok)
    throw new Error(
      response.status === 429
        ? tLabel("Access limit reached. Guest visits have a 24-hour cooldown.")
        : response.status >= 500
          ? tLabel(
              "The service is temporarily unavailable. Please try again shortly.",
            )
          : response.status === 401
            ? tLabel("Check your username and password.")
            : tr(
                `Request failed (${response.status}). Please try again.`,
                `Error de solicitud (${response.status}). Inténtalo de nuevo.`,
              ),
    );
  return response.json();
}
export function useData<T>(url: string) {
  return useQuery({ queryKey: [url], queryFn: () => request<T>(url) });
}
export type Item = {
  id: string;
  eventId: string;
  eventType: string;
  source: string;
  created: string;
  state: string;
  priority: string;
  correlationId: string;
};
export type Metrics = {
  accepted: number;
  durationMs: number;
  throughput: number;
  averageMs: number | null;
  completed: number;
  deadLetter: number;
  processing: number;
  pending: number;
  retrying: number;
  duplicates: number;
  operations: number;
  p95: number | null;
  p50: number | null;
  p99: number | null;
  rejected: number;
  events: Item[];
  previous: number;
  points: {
    at: string;
    count: number;
    completed: number;
    active: number;
    failed: number;
  }[];
  generated: boolean;
  cancelled: boolean;
};
