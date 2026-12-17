import { Avatar, Progress, Tag, Tooltip } from 'antd';
import { CalendarOutlined } from '@ant-design/icons';
import { useTranslation } from 'react-i18next';
import type { TaskListDto } from '../api/types';
import { formatDueDate, isOverdue } from '../utils/dates';
import { initials } from '../utils/labels';
import { PriorityBadge } from './badges';

export interface TaskCardProps {
  task: TaskListDto;
  onClick?: (task: TaskListDto) => void;
}

/** Kanban card: title, priority badge, tags, assignee avatar, due date, subtask progress. */
export default function TaskCard({ task, onClick }: TaskCardProps) {
  const { t } = useTranslation();
  const overdue = isOverdue(task.dueDate) && task.status !== 'Done';
  const subtaskPercent =
    task.subtaskTotal > 0 ? Math.round((task.subtaskCompleted / task.subtaskTotal) * 100) : 0;

  return (
    <div
      data-testid={`task-card-${task.id}`}
      onClick={() => onClick?.(task)}
      style={{
        background: 'var(--tf-card-bg, #ffffff)',
        borderRadius: 8,
        border: '1px solid rgba(128,128,128,0.25)',
        padding: '10px 12px',
        cursor: onClick ? 'pointer' : 'default',
        boxShadow: '0 1px 2px rgba(0,0,0,0.06)',
      }}
    >
      <div style={{ display: 'flex', justifyContent: 'space-between', gap: 8 }}>
        <span data-testid="task-card-title" style={{ fontWeight: 600, flex: 1 }}>
          {task.title}
        </span>
        <PriorityBadge priority={task.priority} />
      </div>

      {task.tags.length > 0 && (
        <div style={{ marginTop: 6, display: 'flex', flexWrap: 'wrap', gap: 4 }}>
          {task.tags.map((tag) => (
            <Tag key={tag.id} color={tag.color} style={{ marginInlineEnd: 0, fontSize: 11, lineHeight: '18px' }}>
              {tag.name}
            </Tag>
          ))}
        </div>
      )}

      <div
        style={{
          marginTop: 8,
          display: 'flex',
          alignItems: 'center',
          justifyContent: 'space-between',
          gap: 8,
          minHeight: 24,
        }}
      >
        <span style={{ display: 'flex', alignItems: 'center', gap: 6 }}>
          {task.assigneeName ? (
            <Tooltip title={task.assigneeName}>
              <Avatar size="small" style={{ backgroundColor: '#1677ff' }}>
                {initials(task.assigneeName)}
              </Avatar>
            </Tooltip>
          ) : (
            <span data-testid="unassigned" style={{ fontSize: 11, color: 'rgba(128,128,128,0.8)' }}>
              {t('common.unassigned')}
            </span>
          )}
          {task.dueDate && (
            <span
              data-testid="due-date"
              style={{
                fontSize: 12,
                color: overdue ? '#ff4d4f' : undefined,
                fontWeight: overdue ? 600 : 400,
              }}
            >
              <CalendarOutlined /> {formatDueDate(task.dueDate)}
            </span>
          )}
        </span>

        {task.subtaskTotal > 0 && (
          <span style={{ display: 'flex', alignItems: 'center', gap: 6, minWidth: 72 }}>
            <span data-testid="subtask-progress" style={{ fontSize: 11, whiteSpace: 'nowrap' }}>
              {task.subtaskCompleted}/{task.subtaskTotal}
            </span>
            <Progress
              percent={subtaskPercent}
              size={[48, 4]}
              showInfo={false}
              strokeColor={subtaskPercent === 100 ? '#52c41a' : undefined}
            />
          </span>
        )}
      </div>
    </div>
  );
}