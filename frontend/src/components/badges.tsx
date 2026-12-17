import { Tag } from 'antd';
import { useTranslation } from 'react-i18next';
import type { TaskPriority, WorkflowStatus } from '../api/types';
import { PRIORITY_META, STATUS_META } from '../utils/labels';

/** Colored tag for a task priority (Low=default … Urgent=red). */
export function PriorityBadge({ priority }: { priority: TaskPriority }) {
  const { t } = useTranslation();
  const meta = PRIORITY_META[priority] ?? PRIORITY_META.Medium;
  return (
    <Tag color={meta.color} data-testid={`priority-badge-${priority}`}>
      {t(`priority.${priority}`)}
    </Tag>
  );
}

/** Colored tag for a workflow status. */
export function StatusTag({ status }: { status: WorkflowStatus }) {
  const { t } = useTranslation();
  const meta = STATUS_META[status] ?? STATUS_META.Todo;
  return (
    <Tag color={meta.color} data-testid={`status-tag-${status}`}>
      {t(`status.${status}`)}
    </Tag>
  );
}