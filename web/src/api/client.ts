import type {
  AnalysisSummary,
  FindingEvidenceResponse,
  FindingRecommendation,
  FindingRecord,
  FindingsResponse,
  HealthResponse,
  QueryDetail,
  QueryHistory,
} from './types';

export class ApiRequestError extends Error {
  readonly code: string;
  readonly status: number;

  constructor(code: string, message: string, status: number) {
    super(message);
    this.name = 'ApiRequestError';
    this.code = code;
    this.status = status;
  }
}

interface ErrorEnvelope {
  error?: {
    code?: unknown;
    message?: unknown;
    status?: unknown;
  };
}

function isAbortError(error: unknown): boolean {
  return error instanceof DOMException && error.name === 'AbortError';
}

export function toApiRequestError(error: unknown): ApiRequestError {
  if (error instanceof ApiRequestError) {
    return error;
  }

  return new ApiRequestError(
    'service_unavailable',
    'The Advisor API could not be reached. Confirm the local API is running on loopback.',
    0,
  );
}

export async function apiGet<T>(path: string, signal?: AbortSignal): Promise<T> {
  let response: Response;
  try {
    response = await fetch(path, {
      method: 'GET',
      headers: { Accept: 'application/json' },
      signal,
      cache: 'no-store',
    });
  } catch (error) {
    if (isAbortError(error)) {
      throw error;
    }

    throw toApiRequestError(error);
  }

  const contentType = response.headers.get('content-type') ?? '';
  if (!response.ok) {
    let code = 'request_failed';
    let message = `The request failed with status ${response.status}.`;
    if (contentType.includes('application/json')) {
      try {
        const body = (await response.json()) as ErrorEnvelope;
        if (typeof body.error?.code === 'string') {
          code = body.error.code;
        }

        if (typeof body.error?.message === 'string') {
          message = body.error.message;
        }
      } catch {
        // Keep the generic structured error when the body is not valid JSON.
      }
    }

    throw new ApiRequestError(code, message, response.status);
  }

  if (!contentType.includes('application/json')) {
    throw new ApiRequestError(
      'invalid_response',
      'The Advisor API returned an unexpected response format.',
      response.status,
    );
  }

  try {
    return (await response.json()) as T;
  } catch {
    throw new ApiRequestError(
      'invalid_response',
      'The Advisor API returned invalid JSON.',
      response.status,
    );
  }
}

export const advisorApi = {
  getHealth: (signal?: AbortSignal) => apiGet<HealthResponse>('/health', signal),
  getAnalysis: (signal?: AbortSignal) => apiGet<AnalysisSummary>('/v1/analyses/demo', signal),
  getFindings: (signal?: AbortSignal) => apiGet<FindingsResponse>('/v1/analyses/demo/findings', signal),
  getQueryDetail: (queryId: string, signal?: AbortSignal) =>
    apiGet<QueryDetail>(`/v1/analyses/demo/queries/${encodeURIComponent(queryId)}`, signal),
  getQueryHistory: (historyPath: string, signal?: AbortSignal) =>
    apiGet<QueryHistory>(historyPath, signal),
  getFinding: (findingPath: string, signal?: AbortSignal) =>
    apiGet<FindingRecord>(findingPath, signal),
  getFindingEvidence: (findingPath: string, signal?: AbortSignal) =>
    apiGet<FindingEvidenceResponse>(`${findingPath}/evidence`, signal),
  getFindingRecommendation: (findingPath: string, signal?: AbortSignal) =>
    apiGet<FindingRecommendation>(`${findingPath}/recommendation`, signal),
};
