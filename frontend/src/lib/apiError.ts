import axios from 'axios';

export class ApiError extends Error {
  status: number;
  errorCode: string;
  fieldErrors?: Record<string, string[]>;
  currentVersion?: number;
  traceId?: string;

  constructor(params: {
    message: string;
    status: number;
    errorCode?: string;
    fieldErrors?: Record<string, string[]>;
    currentVersion?: number;
    traceId?: string;
  }) {
    super(params.message);
    this.name = 'ApiError';
    this.status = params.status;
    this.errorCode = params.errorCode ?? 'request_error';
    this.fieldErrors = params.fieldErrors;
    this.currentVersion = params.currentVersion;
    this.traceId = params.traceId;
  }
}

export function normalizeApiError(err: unknown): ApiError {
  if (err instanceof ApiError) return err;

  if (axios.isAxiosError(err)) {
    if (!err.response) {
      return new ApiError({
        message: 'Unable to reach the server. Please check your network or ensure the backend API is running.',
        status: 0,
        errorCode: 'network_error',
      });
    }

    const data = err.response.data as Record<string, unknown> | undefined;
    const status = err.response.status;
    const detail = typeof data?.detail === 'string' ? data.detail : undefined;
    const title = typeof data?.title === 'string' ? data.title : undefined;
    const errorCode = typeof data?.errorCode === 'string' ? data.errorCode : `http_${status}`;
    const fieldErrors =
      data?.errors && typeof data.errors === 'object'
        ? (data.errors as Record<string, string[]>)
        : undefined;
    const currentVersion =
      typeof data?.currentVersion === 'number' ? data.currentVersion : undefined;
    const traceId = typeof data?.traceId === 'string' ? data.traceId : undefined;

    return new ApiError({
      message: detail || title || err.message || 'Request failed.',
      status,
      errorCode,
      fieldErrors,
      currentVersion,
      traceId,
    });
  }

  return new ApiError({
    message: err instanceof Error ? err.message : 'An unexpected error occurred.',
    status: 500,
    errorCode: 'unexpected_error',
  });
}
