import { useCallback, useEffect, useState, type DependencyList } from 'react';
import { toApiRequestError, type ApiRequestError } from '../api/client';

export type AsyncStatus = 'loading' | 'success' | 'error';

export interface AsyncState<T> {
  status: AsyncStatus;
  data: T | null;
  error: ApiRequestError | null;
  reload: () => void;
}

function isAbortError(error: unknown): boolean {
  return error instanceof DOMException && error.name === 'AbortError';
}

export function useAsync<T>(
  loader: (signal: AbortSignal) => Promise<T>,
  deps: DependencyList,
): AsyncState<T> {
  const [reloadCount, setReloadCount] = useState(0);
  const [state, setState] = useState<{
    status: AsyncStatus;
    data: T | null;
    error: ApiRequestError | null;
  }>({ status: 'loading', data: null, error: null });

  const reload = useCallback(() => {
    setReloadCount((value) => value + 1);
  }, []);

  useEffect(() => {
    const controller = new AbortController();
    let active = true;
    setState({ status: 'loading', data: null, error: null });

    loader(controller.signal)
      .then((data) => {
        if (active) {
          setState({ status: 'success', data, error: null });
        }
      })
      .catch((error: unknown) => {
        if (!active || isAbortError(error)) {
          return;
        }

        setState({ status: 'error', data: null, error: toApiRequestError(error) });
      });

    return () => {
      active = false;
      controller.abort();
    };
    // The caller owns the dependency list; reloadCount intentionally retriggers the request.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [reloadCount, ...deps]);

  return { ...state, reload };
}
