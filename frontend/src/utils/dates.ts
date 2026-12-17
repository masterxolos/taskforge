import dayjs, { type Dayjs } from 'dayjs';
import relativeTime from 'dayjs/plugin/relativeTime';

dayjs.extend(relativeTime);

const MIDNIGHT_UTC = /T00:00:00(\.0+)?Z?$/;

/**
 * A due date is a calendar day, not an instant. New values are stored as YYYY-MM-DDT00:00:00Z and are
 * read as that day regardless of the viewer's time zone. Older values that carry a time of day are
 * converted to local time first, then truncated to the day.
 */
export function parseDueDate(value: string): Dayjs {
  return MIDNIGHT_UTC.test(value) ? dayjs(value.slice(0, 10)) : dayjs(value).startOf('day');
}

/** Serializes a picked calendar day for the API as YYYY-MM-DDT00:00:00Z, or null. */
export function toApiDueDate(value: Dayjs | null | undefined): string | null {
  if (!value) return null;
  return `${value.format('YYYY-MM-DD')}T00:00:00Z`;
}

/**
 * A task is overdue when its due date (date part) is strictly before today.
 * Due today is NOT overdue; null/undefined/invalid values are never overdue.
 */
export function isOverdue(dueDate: string | null | undefined, now?: Date): boolean {
  if (!dueDate) return false;
  const due = parseDueDate(dueDate);
  if (!due.isValid()) return false;
  const reference = now ? dayjs(now) : dayjs();
  return due.startOf('day').isBefore(reference.startOf('day'));
}

/** True when the due date falls on today's calendar day. */
export function isDueToday(dueDate: string | null | undefined, now?: Date): boolean {
  if (!dueDate) return false;
  const due = parseDueDate(dueDate);
  if (!due.isValid()) return false;
  const reference = now ? dayjs(now) : dayjs();
  return due.startOf('day').isSame(reference.startOf('day'));
}

/** Formats a due date for compact display, e.g. "Dec 24, 2026". Empty string when nullish. */
export function formatDueDate(dueDate: string | null | undefined): string {
  if (!dueDate) return '';
  const d = parseDueDate(dueDate);
  return d.isValid() ? d.format('MMM D, YYYY') : '';
}

/** Relative "x hours ago" style label for activity feeds. */
export function fromNow(dateIso: string): string {
  const d = dayjs(dateIso);
  return d.isValid() ? d.fromNow() : '';
}

/** Serializes a Dayjs-like value to an ISO string for the API, or null. */
export function toApiDate(value: { toISOString(): string } | null | undefined): string | null {
  if (!value) return null;
  const iso = value.toISOString();
  // Trim milliseconds — backend stores DateTime without needing them.
  return iso.replace(/\.\d{3}Z$/, 'Z');
}