import axios from 'axios';

/** RFC7807 ProblemDetails shape returned by the backend. */
export interface ProblemDetails {
  type?: string;
  title?: string;
  status?: number;
  detail?: string;
  errors?: Record<string, string[]>;
}

/**
 * Extracts a human-readable message from an error thrown by the API client.
 * Handles validation `errors` dictionaries, ProblemDetails `detail`/`title`,
 * network failures and plain Errors. Pure function — unit-testable offline.
 */
export function extractErrorMessage(err: unknown): string {
  if (axios.isAxiosError(err)) {
    const data = err.response?.data as ProblemDetails | undefined;
    if (data && typeof data === 'object') {
      if (data.errors && Object.keys(data.errors).length > 0) {
        return Object.values(data.errors)
          .flat()
          .filter(Boolean)
          .join(' ');
      }
      if (typeof data.detail === 'string' && data.detail.length > 0) return data.detail;
      if (typeof data.title === 'string' && data.title.length > 0) return data.title;
    }
    if (!err.response) {
      return 'Network error. Could not reach the server.';
    }
    const status = err.response.status;
    if (status === 403) return 'You do not have permission to perform this action.';
    if (status === 404) return 'The requested resource was not found.';
  }
  if (err instanceof Error && err.message) return err.message;
  return 'An unexpected error occurred.';
}