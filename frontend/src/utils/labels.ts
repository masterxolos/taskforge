import type { TaskPriority, WorkflowStatus } from '../api/types';

/**
 * Renk haritaları (görsel sabitler). Etiket metinleri i18n'dedir:
 * priority.* / status.* / activity.* anahtarlarına bakın.
 */

export interface Meta {
  color: string;
}

/** Priority → antd Tag color. */
export const PRIORITY_META: Record<TaskPriority, Meta> = {
  Low: { color: 'default' },
  Medium: { color: 'blue' },
  High: { color: 'orange' },
  Urgent: { color: 'red' },
};

export const PRIORITIES: TaskPriority[] = ['Low', 'Medium', 'High', 'Urgent'];

/** Workflow status → antd Tag color. */
export const STATUS_META: Record<WorkflowStatus, Meta> = {
  Backlog: { color: 'default' },
  Todo: { color: 'geekblue' },
  InProgress: { color: 'gold' },
  Done: { color: 'green' },
};

export const STATUSES: WorkflowStatus[] = ['Backlog', 'Todo', 'InProgress', 'Done'];

/** Solid hex colors per priority (calendar badges, charts). */
export const PRIORITY_HEX: Record<TaskPriority, string> = {
  Low: '#8c8c8c',
  Medium: '#1677ff',
  High: '#fa8c16',
  Urgent: '#ff4d4f',
};

/** Role → antd Tag color. */
export const ROLE_COLORS: Record<string, string> = {
  Admin: 'gold',
  Member: 'blue',
  Viewer: 'default',
};

/** Initials for avatar fallback, e.g. "Ada Lovelace" → "AL". */
export function initials(name: string): string {
  const parts = name.trim().split(/\s+/).filter(Boolean);
  if (parts.length === 0) return '?';
  if (parts.length === 1) return parts[0].slice(0, 2).toUpperCase();
  return (parts[0][0] + parts[parts.length - 1][0]).toUpperCase();
}