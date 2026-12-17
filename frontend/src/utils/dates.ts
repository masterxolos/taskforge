import dayjs from 'dayjs';
import relativeTime from 'dayjs/plugin/relativeTime';

dayjs.extend(relativeTime);

/**
 * A task is overdue when its due date (date part) is strictly before today.
 * Due today is NOT overdue; null/undefined/invalid values are never overdue.
 */
export function isOverdue(dueDate: string | null | undefined, now?: Date): boolean {
  if (!dueDate) return false;
  const due = dayjs(dueDate);
  if (!due.isValid()) return false;
  const reference = now ? dayjs(now) : dayjs();
  return due.startOf('day').isBefore(reference.startOf('day'));
}

/** True when the due date falls on today's calendar day. */
export function isDueToday(dueDate: string | null | undefined, now?: Date): boolean {
  if (!dueDate) return false;
  const due = dayjs(dueDate);
  if (!due.isValid()) return false;
  const reference = now ? dayjs(now) : dayjs();
  return due.startOf('day').isSame(reference.startOf('day'));
}

/** Formats a due date for compact display, e.g. "Dec 24, 2026". Empty string when nullish. */
export function formatDueDate(dueDate: string | null | undefined): string {
  if (!dueDate) return '';
  const d = dayjs(dueDate);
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