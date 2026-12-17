import type { ActivityAction, TaskPriority, WorkflowStatus } from '../api/types';

export interface Meta {
  label: string;
  color: string;
}

/** Priority → antd Tag color + readable label. */
export const PRIORITY_META: Record<TaskPriority, Meta> = {
  Low: { label: 'Low', color: 'default' },
  Medium: { label: 'Medium', color: 'blue' },
  High: { label: 'High', color: 'orange' },
  Urgent: { label: 'Urgent', color: 'red' },
};

export const PRIORITIES: TaskPriority[] = ['Low', 'Medium', 'High', 'Urgent'];

/** Workflow status → antd Tag color + readable label. */
export const STATUS_META: Record<WorkflowStatus, Meta> = {
  Backlog: { label: 'Backlog', color: 'default' },
  Todo: { label: 'Todo', color: 'geekblue' },
  InProgress: { label: 'In Progress', color: 'gold' },
  Done: { label: 'Done', color: 'green' },
};

export const STATUSES: WorkflowStatus[] = ['Backlog', 'Todo', 'InProgress', 'Done'];

/** Solid hex colors per priority (calendar badges, charts). */
export const PRIORITY_HEX: Record<TaskPriority, string> = {
  Low: '#8c8c8c',
  Medium: '#1677ff',
  High: '#fa8c16',
  Urgent: '#ff4d4f',
};

/** Activity action enum → readable label. */
export const ACTIVITY_LABELS: Record<ActivityAction, string> = {
  WorkspaceCreated: 'created the workspace',
  WorkspaceUpdated: 'updated the workspace',
  WorkspaceDeleted: 'deleted the workspace',
  MemberAdded: 'added a member',
  MemberRemoved: 'removed a member',
  MemberRoleChanged: 'changed a member role',
  ProjectCreated: 'created project',
  ProjectUpdated: 'updated project',
  ProjectDeleted: 'deleted project',
  TaskCreated: 'created task',
  TaskUpdated: 'updated task',
  TaskDeleted: 'deleted task',
  TaskMoved: 'moved task',
  SubtaskAdded: 'added a subtask to',
  SubtaskUpdated: 'updated a subtask of',
  SubtaskDeleted: 'deleted a subtask of',
  DependencyAdded: 'added a dependency on',
  DependencyRemoved: 'removed a dependency from',
  CommentAdded: 'commented on',
  CommentDeleted: 'deleted a comment on',
  TagCreated: 'created tag',
  TagDeleted: 'deleted tag',
};

export const ACTIVITY_ACTIONS = Object.keys(ACTIVITY_LABELS) as ActivityAction[];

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