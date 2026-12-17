import { describe, expect, it } from 'vitest';
import dayjs from 'dayjs';
import { formatDueDate, isDueToday, isOverdue, toApiDate } from './dates';

const NOW = new Date('2026-12-16T12:00:00Z');

describe('isOverdue', () => {
  it('returns true for a past due date', () => {
    expect(isOverdue('2026-12-15T09:00:00Z', NOW)).toBe(true);
  });

  it('returns false for a future due date', () => {
    expect(isOverdue('2026-12-20T09:00:00Z', NOW)).toBe(false);
  });

  it('returns false when the task is due today (not yet overdue)', () => {
    expect(isOverdue('2026-12-16T05:00:00', NOW)).toBe(false);
  });

  it('returns false for null / undefined', () => {
    expect(isOverdue(null, NOW)).toBe(false);
    expect(isOverdue(undefined, NOW)).toBe(false);
  });

  it('returns false for invalid date strings', () => {
    expect(isOverdue('not-a-date', NOW)).toBe(false);
  });
});

describe('isDueToday', () => {
  it('detects today vs other days (local-time fixtures to avoid TZ drift)', () => {
    // No "Z" suffix → parsed as local time, matching how NOW is compared.
    expect(isDueToday('2026-12-16T10:00:00', NOW)).toBe(true);
    expect(isDueToday('2026-12-17T00:01:00', NOW)).toBe(false);
    expect(isDueToday(null, NOW)).toBe(false);
  });
});

describe('formatDueDate', () => {
  it('formats a valid date compactly', () => {
    expect(formatDueDate('2026-12-24T00:00:00Z')).toBe('Dec 24, 2026');
  });

  it('returns empty string for nullish or invalid input', () => {
    expect(formatDueDate(null)).toBe('');
    expect(formatDueDate(undefined)).toBe('');
    expect(formatDueDate('garbage')).toBe('');
  });
});

describe('toApiDate', () => {
  it('returns null for nullish values', () => {
    expect(toApiDate(null)).toBeNull();
    expect(toApiDate(undefined)).toBeNull();
  });

  it('serializes a Dayjs value without milliseconds', () => {
    const value = dayjs('2026-12-24T10:30:00.500Z');
    expect(toApiDate(value)).toBe('2026-12-24T10:30:00Z');
  });
});