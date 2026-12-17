import { AxiosError, type InternalAxiosRequestConfig, type AxiosResponse } from 'axios';
import { describe, expect, it } from 'vitest';
import { extractErrorMessage } from './errors';

function makeAxiosError(status: number | undefined, data: unknown): AxiosError {
  const response =
    status == null
      ? undefined
      : ({
          status,
          data,
          statusText: '',
          headers: {},
          config: {} as InternalAxiosRequestConfig,
        } as AxiosResponse);
  return new AxiosError('Request failed with status code', 'ERR_BAD_RESPONSE', {} as InternalAxiosRequestConfig, {}, response);
}

describe('extractErrorMessage', () => {
  it('prefers the ProblemDetails detail message (e.g. circular dependency 409)', () => {
    const err = makeAxiosError(409, {
      status: 409,
      title: 'Conflict',
      detail: 'Adding this dependency would create a circular dependency.',
    });
    expect(extractErrorMessage(err)).toBe('Adding this dependency would create a circular dependency.');
  });

  it('joins validation errors dictionary values on 400', () => {
    const err = makeAxiosError(400, {
      status: 400,
      title: 'One or more validation errors occurred.',
      errors: { Title: ['Title is required.'], Priority: ['Priority is invalid.'] },
    });
    expect(extractErrorMessage(err)).toBe('Title is required. Priority is invalid.');
  });

  it('uses the ProblemDetails title when detail is missing', () => {
    const err = makeAxiosError(403, { status: 403, title: 'Forbidden' });
    expect(extractErrorMessage(err)).toBe('Forbidden');
  });

  it('falls back to a friendly message for bare 403/404 responses', () => {
    const err = makeAxiosError(403, undefined);
    expect(extractErrorMessage(err)).toBe('You do not have permission to perform this action.');
  });

  it('reports network errors when there is no response', () => {
    const err = new AxiosError('Network Error', 'ERR_NETWORK');
    expect(extractErrorMessage(err)).toContain('Network error');
  });

  it('handles plain Errors and unknown values', () => {
    expect(extractErrorMessage(new Error('boom'))).toBe('boom');
    expect(extractErrorMessage('weird')).toBe('An unexpected error occurred.');
    expect(extractErrorMessage(null)).toBe('An unexpected error occurred.');
  });
});