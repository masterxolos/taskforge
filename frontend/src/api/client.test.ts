import { beforeEach, describe, expect, it } from 'vitest';
import { TOKEN_KEY, USER_KEY, clearAuth, getToken, setToken } from './client';

describe('token storage helpers', () => {
  beforeEach(() => {
    localStorage.clear();
  });

  it('setToken stores the JWT under taskforge_token and getToken reads it back', () => {
    expect(getToken()).toBeNull();
    setToken('jwt-abc-123');
    expect(localStorage.getItem(TOKEN_KEY)).toBe('jwt-abc-123');
    expect(getToken()).toBe('jwt-abc-123');
  });

  it('clearAuth removes both token and user', () => {
    setToken('jwt-xyz');
    localStorage.setItem(USER_KEY, JSON.stringify({ id: 1, email: 'a@b.c', displayName: 'A' }));
    clearAuth();
    expect(getToken()).toBeNull();
    expect(localStorage.getItem(USER_KEY)).toBeNull();
  });

  it('getToken survives a corrupted user entry without throwing', () => {
    localStorage.setItem(USER_KEY, '{not json');
    setToken('still-here');
    expect(getToken()).toBe('still-here');
  });
});