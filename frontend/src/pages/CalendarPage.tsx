import { useCallback, useEffect, useMemo, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Calendar, Empty, Spin, Tooltip, Typography, message } from 'antd';
import type { Dayjs } from 'dayjs';
import dayjs from 'dayjs';
import * as projectsApi from '../api/projects';
import * as tasksApi from '../api/tasks';
import { extractErrorMessage } from '../api/errors';
import type { TaskListDto } from '../api/types';
import { useWorkspaces } from '../context/WorkspaceContext';
import { useWorkspaceData } from '../hooks/useWorkspaceData';
import { PRIORITY_HEX } from '../utils/labels';
import { parseDueDate } from '../utils/dates';
import TaskModal from '../components/TaskModal';

/** Tasks keyed by "YYYY-MM-DD" for the visible month range. */
type TasksByDay = Map<string, TaskListDto[]>;

export default function CalendarPage() {
  const { t } = useTranslation();
  const { selectedId, selectedWorkspace } = useWorkspaces();
  const { members, tags } = useWorkspaceData(selectedId);
  const canWrite = selectedWorkspace?.myRole === 'Admin' || selectedWorkspace?.myRole === 'Member';
  const [tasksByDay, setTasksByDay] = useState<TasksByDay>(new Map());
  const [loading, setLoading] = useState(false);
  const [current, setCurrent] = useState<Dayjs>(dayjs());
  const [modalTask, setModalTask] = useState<TaskListDto | null>(null);
  const [modalOpen, setModalOpen] = useState(false);

  // Fetch due dates for all workspace projects within the visible month.
  const loadMonth = useCallback(
    async (monthAnchor: Dayjs) => {
      if (selectedId == null) return;
      setLoading(true);
      try {
        const projects = await projectsApi.listProjects(selectedId);
        const start = monthAnchor.startOf('month');
        const end = monthAnchor.endOf('month');

        const results = await Promise.all(
          projects.map((project) =>
            tasksApi
              .listTasks({ projectId: project.id, page: 1, pageSize: 100 })
              .then((paged) => paged.items)
              .catch(() => [] as TaskListDto[]),
          ),
        );

        const byDay: TasksByDay = new Map();
        for (const tasks of results) {
          for (const task of tasks) {
            if (!task.dueDate) continue;
            const due = parseDueDate(task.dueDate);
            if (!due.isValid() || due.isBefore(start.startOf('day')) || due.isAfter(end.endOf('day'))) continue;
            const key = due.format('YYYY-MM-DD');
            const list = byDay.get(key) ?? [];
            list.push(task);
            byDay.set(key, list);
          }
        }
        setTasksByDay(byDay);
      } catch (err) {
        message.error(extractErrorMessage(err));
      } finally {
        setLoading(false);
      }
    },
    [selectedId],
  );

  useEffect(() => {
    void loadMonth(current);
  }, [loadMonth, current]);

  const cellTaskCount = useMemo(() => tasksByDay.size, [tasksByDay]);

  return (
    <div>
      <Typography.Title level={4} style={{ marginTop: 0 }}>
        {t('calendar.title')}
      </Typography.Title>

      {cellTaskCount === 0 && !loading ? (
        <Empty description={t('calendar.emptyMonth')} />
      ) : null}

      <Spin spinning={loading}>
        <Calendar
          value={current}
          onPanelChange={(value) => setCurrent(value)}
          cellRender={(currentDate, info) => {
            if (info.type !== 'date') return null;
            const key = currentDate.format('YYYY-MM-DD');
            const dayTasks = tasksByDay.get(key);
            if (!dayTasks || dayTasks.length === 0) return null;
            return (
              <div>
                <Tooltip
                  title={dayTasks.map((item) => `${item.title} (${t(`priority.${item.priority}`)})`).join('\n')}
                >
                  <div style={{ display: 'flex', flexDirection: 'column', gap: 2 }}>
                    {dayTasks.slice(0, 3).map((task) => (
                      <div
                        key={task.id}
                        data-testid={`calendar-task-${task.id}`}
                        onClick={(e) => {
                          e.stopPropagation();
                          setModalTask(task);
                          setModalOpen(true);
                        }}
                        style={{
                          fontSize: 11,
                          lineHeight: '16px',
                          padding: '0 4px',
                          borderRadius: 3,
                          color: '#fff',
                          background: PRIORITY_HEX[task.priority],
                          overflow: 'hidden',
                          textOverflow: 'ellipsis',
                          whiteSpace: 'nowrap',
                          cursor: 'pointer',
                        }}
                      >
                        {task.title}
                      </div>
                    ))}
                    {dayTasks.length > 3 && (
                      <span style={{ fontSize: 10, color: 'rgba(128,128,128,1)' }}>
                        {t('calendar.moreTasks', { count: dayTasks.length - 3 })}
                      </span>
                    )}
                  </div>
                </Tooltip>
              </div>
            );
          }}
        />
      </Spin>

      <TaskModal
        open={modalOpen}
        task={modalTask}
        projectId={modalTask?.projectId ?? null}
        workspaceId={selectedId}
        members={members}
        tags={tags}
        canWrite={canWrite}
        onClose={() => {
          setModalOpen(false);
          setModalTask(null);
        }}
        onSaved={() => void loadMonth(current)}
      />
    </div>
  );
}