import { afterEach, describe, expect, it, vi } from 'vitest';
import { ApiRequestError, advisorApi, apiGet } from './client';

function jsonResponse(body: unknown, status = 200) {
  return new Response(JSON.stringify(body), {
    status,
    headers: { 'content-type': 'application/json' },
  });
}

afterEach(() => {
  vi.unstubAllGlobals();
  vi.restoreAllMocks();
});

describe('advisor API client', () => {
  it('requests the fixture-only analysis endpoint without query parameters or bodies', async () => {
    const fetchMock = vi.fn().mockResolvedValue(jsonResponse({ ok: true }));
    vi.stubGlobal('fetch', fetchMock);

    await expect(apiGet<{ ok: boolean }>('/v1/analyses/demo')).resolves.toEqual({ ok: true });
    expect(fetchMock).toHaveBeenCalledWith(
      '/v1/analyses/demo',
      expect.objectContaining({
        method: 'GET',
        cache: 'no-store',
        headers: { Accept: 'application/json' },
      }),
    );
    const options = fetchMock.mock.calls[0][1] as RequestInit;
    expect(options.body).toBeUndefined();
  });

  it('maps structured API errors to ApiRequestError', async () => {
    vi.stubGlobal(
      'fetch',
      vi.fn().mockResolvedValue(
        jsonResponse(
          {
            error: {
              code: 'query_not_found',
              message: 'The requested synthetic query was not found in demo mode.',
              status: 404,
            },
          },
          404,
        ),
      ),
    );

    await expect(advisorApi.getQueryDetail('999')).rejects.toMatchObject({
      name: 'ApiRequestError',
      code: 'query_not_found',
      status: 404,
      message: 'The requested synthetic query was not found in demo mode.',
    });
  });

  it('reports network failures as service unavailable', async () => {
    vi.stubGlobal('fetch', vi.fn().mockRejectedValue(new TypeError('Failed to fetch')));

    await expect(apiGet('/v1/analyses/demo')).rejects.toEqual(
      expect.objectContaining({ code: 'service_unavailable', status: 0 }),
    );
  });

  it('rejects non-JSON responses', async () => {
    vi.stubGlobal(
      'fetch',
      vi.fn().mockResolvedValue(new Response('<html>not json</html>', { status: 200 })),
    );

    await expect(apiGet('/v1/analyses/demo')).rejects.toBeInstanceOf(ApiRequestError);
  });
});
