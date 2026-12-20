import { useCallback, useEffect, useRef, useState } from "react";

export const POLL_INTERVAL_MS = 60_000;

// Loads /api/repos and re-polls it. The server caches the GitHub data, so polls are cheap;
// refresh() asks the server to skip its cache. A failed poll keeps the last good data.
export default function useSnapshot({ pollMs = POLL_INTERVAL_MS, fetchImpl } = {}) {
  const [state, setState] = useState({ data: null, loading: true, refreshing: false, error: null });
  const inFlight = useRef(false);
  const mounted = useRef(true);
  const load = useCallback(async (force) => {
    if (inFlight.current) return;
    inFlight.current = true;
    const doFetch = fetchImpl ?? ((...args) => fetch(...args));
    setState((prev) => ({ ...prev, refreshing: force }));
    try {
      const response = await doFetch(force ? "/api/repos?refresh=true" : "/api/repos");
      if (!response.ok) throw new Error(`Request failed (${response.status})`);
      const data = await response.json();
      if (mounted.current) setState({ data, loading: false, refreshing: false, error: null });
    } catch (error) {
      if (mounted.current) setState((prev) => ({ ...prev, loading: false, refreshing: false, error: error.message }));
    } finally {
      inFlight.current = false;
    }
  }, [fetchImpl]);

  useEffect(() => {
    mounted.current = true;
    load(false);
    const timer = pollMs ? setInterval(() => load(false), pollMs) : null;
    return () => {
      mounted.current = false;
      if (timer) clearInterval(timer);
    };
  }, [load, pollMs]);

  const refresh = useCallback(() => load(true), [load]);
  return { ...state, refresh };
}
