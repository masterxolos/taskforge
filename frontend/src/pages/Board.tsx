import { useCallback, useEffect, useMemo, useRef, useState } from 'react';
import { useSearchParams } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import {
  DndContext,
  PointerSensor,
  KeyboardSensor,
  useSensor,
  useSensors,
  useDroppable,
  type DragEndEvent,
} from '@dnd-kit/core';
import {
  SortableContext,
  sortableKeyboardCoordinates,
  verticalListSortingStrategy,
  useSortable,
} from '@dnd-kit/sortable';
import { CSS } from '@dnd-kit/utilities';
import {
  Badge,
  Button,
  Card,
  Empty,
  Input,
  Select,
  Space,
  Spin,
  Typography,
  message,
} from 'antd';
import { ArrowDownOutlined, ArrowUpOutlined, PlusOutlined, SearchOutlined } from '@ant-design/icons';
import * as projectsApi from '../api/projects';
import * as tasksApi from '../api/tasks';
import { extractErrorMessage } from '../api/errors';
import type { ProjectDto, SortDirection, TaskListDto, TaskPriority, TaskSortField, WorkflowStatus } from '../api/types';
import { useWorkspaces } from '../context/WorkspaceContext';
import { useWorkspaceData } from '../hooks/useWorkspaceData';
import { KANBAN_COLUMNS, computeInsertOrderIndex, groupTasksByStatus, reorderColumnIds, reindexColumn } from '../utils/kanban';
import { PRIORITIES, initials } from '../utils/labels';
import TaskCard from '../components/TaskCard';
import TaskModal from '../components/TaskModal';

const SORT_FIELDS: TaskSortField[] = ['OrderIndex', 'CreatedAt', 'DueDate', 'Priority', 'Title'];

/** Sıralama seçeneklerinin çevrilmiş etiketleri (i18n anahtarları board.* / common.*). */
function sortOptionLabel(field: TaskSortField, t: (key: string) => string): string {
  switch (field) {
    case 'OrderIndex':
      return t('board.sortManual');
    case 'CreatedAt':
      return t('board.sortCreated');
    default:
      return t(`common.${field === 'DueDate' ? 'dueDate' : field === 'Priority' ? 'priority' : 'title'}`);
  }
}

function SortableTaskCard({ task, onOpen }: { task: TaskListDto; onOpen: (task: TaskListDto) => void }) {
  const { attributes, listeners, setNodeRef, transform, transition, isDragging } = useSortable({
    id: task.id,
    data: { type: 'card', status: task.status },
  });

  return (
    <div
      ref={setNodeRef}
      style={{
        transform: CSS.Transform.toString(transform),
        transition,
        opacity: isDragging ? 0.5 : 1,
        touchAction: 'none',
      }}
      {...attributes}
      {...listeners}
    >
      <TaskCard task={task} onClick={onOpen} />
    </div>
  );
}

function BoardColumn({
  status,
  tasks,
  onOpen,
}: {
  status: WorkflowStatus;
  tasks: TaskListDto[];
  onOpen: (task: TaskListDto) => void;
}) {
  const { t } = useTranslation();
  const { setNodeRef, isOver } = useDroppable({ id: `col-${status}` });

  return (
    <Card
      size="small"
      title={
        <Space>
          <span>{t(`status.${status}`)}</span>
          <Badge count={tasks.length} showZero color="#1677ff" overflowCount={999} />
        </Space>
      }
      styles={{ body: { padding: 8, minHeight: 120 } }}
      style={{ background: 'transparent' }}
    >
      <div
        ref={setNodeRef}
        style={{
          display: 'flex',
          flexDirection: 'column',
          gap: 8,
          minHeight: 100,
          borderRadius: 8,
          outline: isOver ? '2px dashed #1677ff' : 'none',
          padding: 4,
        }}
      >
        <SortableContext items={tasks.map((t) => t.id)} strategy={verticalListSortingStrategy}>
          {tasks.map((task) => (
            <SortableTaskCard key={task.id} task={task} onOpen={onOpen} />
          ))}
        </SortableContext>
      </div>
    </Card>
  );
}

export default function BoardPage() {
  const { t } = useTranslation();
  const [searchParams, setSearchParams] = useSearchParams();
  const { selectedId, selectedWorkspace } = useWorkspaces();
  const { members, tags } = useWorkspaceData(selectedId);

  const [projects, setProjects] = useState<ProjectDto[]>([]);
  const projectIdParam = searchParams.get('projectId');
  const projectId = projectIdParam ? Number(projectIdParam) : null;

  const [tasks, setTasks] = useState<TaskListDto[]>([]);
  const [loading, setLoading] = useState(false);
  const [notFound, setNotFound] = useState(false);

  // Filters
  const [searchInput, setSearchInput] = useState('');
  const [debouncedSearch, setDebouncedSearch] = useState('');
  const [priorityFilter, setPriorityFilter] = useState<TaskPriority[]>([]);
  const [assigneeFilter, setAssigneeFilter] = useState<number | null>(null);
  const [tagFilter, setTagFilter] = useState<number[]>([]);
  const [sortBy, setSortBy] = useState<TaskSortField>('OrderIndex');
  const [sortDir, setSortDir] = useState<SortDirection>('Asc');

  // Task modal
  const [modalTask, setModalTask] = useState<TaskListDto | null>(null);
  const [modalOpen, setModalOpen] = useState(false);

  const canWrite = selectedWorkspace?.myRole === 'Admin' || selectedWorkspace?.myRole === 'Member';

  // Debounce search input (~300ms).
  useEffect(() => {
    const timer = window.setTimeout(() => setDebouncedSearch(searchInput), 300);
    return () => window.clearTimeout(timer);
  }, [searchInput]);

  // Projects of the CURRENT workspace. The URL's projectId can belong to another workspace
  // (stale after a workspace switch) — validate it against the fresh list and fall back to
  // the first project, otherwise the board keeps showing the previous workspace's tasks.
  const [projectsForWs, setProjectsForWs] = useState<number | null>(null);

  useEffect(() => {
    if (selectedId == null) return;
    let cancelled = false;
    projectsApi
      .listProjects(selectedId)
      .then((list) => {
        if (cancelled) return;
        setProjects(list);
        setProjectsForWs(selectedId);
        const valid = projectIdParam != null && list.some((p) => p.id === Number(projectIdParam));
        if (!valid) {
          setSearchParams(list.length > 0 ? { projectId: String(list[0].id) } : {}, { replace: true });
        }
      })
      .catch((err) => {
        if (cancelled) return;
        setProjectsForWs(selectedId);
        message.error(extractErrorMessage(err));
      });
    return () => {
      cancelled = true;
    };
  }, [selectedId, projectIdParam, setSearchParams]);

  // Clear the previous workspace's board immediately on switch (spinner instead of stale cards).
  useEffect(() => {
    setTasks([]);
    setLoading(true);
  }, [selectedId]);

  const fetchTasks = useCallback(async () => {
    // Wait until projects for the current workspace are loaded; never fetch with a stale projectId.
    if (projectsForWs !== selectedId) return;
    // Also require the id to exist in the freshly loaded list — covers direct navigation to an
    // invalid ?projectId= before setSearchParams has replaced it (avoids a 404 round-trip).
    if (projectId == null || Number.isNaN(projectId) || !projects.some((p) => p.id === projectId)) {
      setTasks([]);
      setLoading(false);
      return;
    }
    setLoading(true);
    setNotFound(false);
    try {
      const items = await tasksApi.listAllTasks({
        projectId,
        status: undefined, // all columns are shown; filtering by status would hide cards
        priority: priorityFilter.length > 0 ? priorityFilter : undefined,
        assigneeId: assigneeFilter,
        tagIds: tagFilter.length > 0 ? tagFilter : undefined,
        search: debouncedSearch || undefined,
        sortBy,
        sortDir,
      });
      setTasks(items);
    } catch (err) {
      const msg = extractErrorMessage(err);
      if (/not found/i.test(msg)) setNotFound(true);
      message.error(msg);
    } finally {
      setLoading(false);
    }
  }, [selectedId, projectsForWs, projectId, projects, priorityFilter, assigneeFilter, tagFilter, debouncedSearch, sortBy, sortDir]);

  useEffect(() => {
    void fetchTasks();
  }, [fetchTasks]);

  // Manual (orderIndex) order is the only one a drag can change. With another sort the server order is
  // kept, so the Sort dropdown actually changes the cards' order. With a filter or search active some
  // cards are hidden, so a drop position counted among the visible cards would be wrong.
  const manualOrder = sortBy === 'OrderIndex' && sortDir === 'Asc';
  const filtersActive =
    priorityFilter.length > 0 || assigneeFilter != null || tagFilter.length > 0 || !!debouncedSearch;
  const exactDropPosition = manualOrder && !filtersActive;

  const groups = useMemo(() => groupTasksByStatus(tasks, !manualOrder), [tasks, manualOrder]);

  const sensors = useSensors(
    useSensor(PointerSensor, { activationConstraint: { distance: 6 } }),
    useSensor(KeyboardSensor, { coordinateGetter: sortableKeyboardCoordinates }),
  );

  // Snapshot for optimistic-update rollback.
  const snapshotRef = useRef<TaskListDto[] | null>(null);

  const handleDragEnd = async (event: DragEndEvent) => {
    const { active, over } = event;
    if (!over || active.id === over.id) return;

    const activeId = Number(active.id);
    const activeTask = tasks.find((t) => t.id === activeId);
    if (!activeTask) return;

    // Determine destination column + insertion point.
    let targetStatus: WorkflowStatus;
    let overCardId: number | null = null;
    if (typeof over.id === 'string' && over.id.startsWith('col-')) {
      targetStatus = over.id.slice(4) as WorkflowStatus;
    } else {
      const overTask = tasks.find((t) => t.id === Number(over.id));
      if (!overTask) return;
      targetStatus = overTask.status;
      overCardId = overTask.id;
    }

    // Sorted or filtered board: the drop position among visible cards does not map to a real position,
    // so only the column changes; the backend appends the task to the end of that column.
    if (!exactDropPosition) {
      if (targetStatus === activeTask.status) return;
      snapshotRef.current = tasks;
      setTasks(tasks.map((t) => (t.id === activeId ? { ...t, status: targetStatus } : t)));
      try {
        await tasksApi.moveTask(activeId, { status: targetStatus, orderIndex: null });
        void fetchTasks();
      } catch (err) {
        if (snapshotRef.current) setTasks(snapshotRef.current);
        message.error(extractErrorMessage(err));
      } finally {
        snapshotRef.current = null;
      }
      return;
    }

    // Optimistic move: place the task in the target column at the drop position.
    const moved = tasks.map((t) => (t.id === activeId ? { ...t, status: targetStatus } : t));
    const movedGroups = groupTasksByStatus(moved);
    const orderedIds = reorderColumnIds(movedGroups[targetStatus], activeId, overCardId);
    const reordered = reindexColumn(moved, targetStatus, orderedIds);

    // orderIndex to send: position within the destination column excluding the dragged task.
    const destWithoutActive = groups[targetStatus].filter((t) => t.id !== activeId);
    const orderIndex = computeInsertOrderIndex(destWithoutActive, overCardId);

    snapshotRef.current = tasks;
    setTasks(reordered);

    try {
      await tasksApi.moveTask(activeId, { status: targetStatus, orderIndex });
    } catch (err) {
      if (snapshotRef.current) setTasks(snapshotRef.current);
      message.error(extractErrorMessage(err));
    } finally {
      snapshotRef.current = null;
    }
  };

  const openTask = (task: TaskListDto) => {
    setModalTask(task);
    setModalOpen(true);
  };

  if (loading && tasks.length === 0) {
    return (
      <div style={{ display: 'flex', justifyContent: 'center', padding: 80 }}>
        <Spin size="large" />
      </div>
    );
  }

  if (projects.length === 0 && !loading) {
    return (
      <Empty description={t('board.noProjects')}>
        <Button type="primary" onClick={() => setSearchParams({})}>
          {t('board.goToProjects')}
        </Button>
      </Empty>
    );
  }

  if (notFound) {
    return <Empty description={t('board.projectNotFound')} />;
  }

  return (
    <div>
      <Space style={{ width: '100%', justifyContent: 'space-between', marginBottom: 12 }} wrap>
        <Typography.Title level={4} style={{ margin: 0 }}>
          {t('board.title')}
        </Typography.Title>
        {canWrite && (
          <Button
            type="primary"
            icon={<PlusOutlined />}
            disabled={projectId == null}
            onClick={() => {
              setModalTask(null);
              setModalOpen(true);
            }}
          >
            {t('board.newTask')}
          </Button>
        )}
      </Space>

      <Card size="small" styles={{ body: { padding: 12 } }} style={{ marginBottom: 16 }}>
        <Space wrap size="middle">
          <Select
            aria-label="Project"
            style={{ minWidth: 180 }}
            value={projectId ?? undefined}
            placeholder={t('board.selectProject')}
            onChange={(value: number) => setSearchParams({ projectId: String(value) })}
            options={projects.map((p) => ({ value: p.id, label: p.name }))}
          />
          <Input
            aria-label="Search tasks"
            allowClear
            prefix={<SearchOutlined />}
            placeholder={t('board.searchPlaceholder')}
            style={{ width: 200 }}
            value={searchInput}
            onChange={(e) => setSearchInput(e.target.value)}
          />
          <Select
            aria-label="Priority filter"
            mode="multiple"
            allowClear
            placeholder={t('common.priority')}
            style={{ minWidth: 160 }}
            value={priorityFilter}
            onChange={(values: TaskPriority[]) => setPriorityFilter(values)}
            options={PRIORITIES.map((p) => ({ value: p, label: t(`priority.${p}`) }))}
          />
          <Select
            aria-label="Assignee filter"
            allowClear
            placeholder={t('common.assignee')}
            style={{ minWidth: 160 }}
            value={assigneeFilter}
            onChange={(value?: number) => setAssigneeFilter(value ?? null)}
            options={members.map((m) => ({
              value: m.userId,
              label: (
                <Space size={4}>
                  <span
                    style={{
                      display: 'inline-flex',
                      width: 18,
                      height: 18,
                      borderRadius: '50%',
                      background: '#1677ff',
                      color: '#fff',
                      fontSize: 9,
                      alignItems: 'center',
                      justifyContent: 'center',
                    }}
                  >
                    {initials(m.displayName)}
                  </span>
                  {m.displayName}
                </Space>
              ),
            }))}
          />
          <Select
            aria-label="Tag filter"
            mode="multiple"
            allowClear
            placeholder={t('common.tags')}
            style={{ minWidth: 140 }}
            value={tagFilter}
            onChange={(values: number[]) => setTagFilter(values)}
            options={tags.map((t) => ({ value: t.id, label: t.name }))}
          />
          <Select
            aria-label="Sort by"
            style={{ minWidth: 140 }}
            value={sortBy}
            onChange={(value: TaskSortField) => setSortBy(value)}
            options={SORT_FIELDS.map((field) => ({ value: field, label: sortOptionLabel(field, t) }))}
          />
          <Button
            icon={sortDir === 'Asc' ? <ArrowUpOutlined /> : <ArrowDownOutlined />}
            onClick={() => setSortDir((d) => (d === 'Asc' ? 'Desc' : 'Asc'))}
            aria-label={t('board.toggleSortDirection')}
          >
            {sortDir === 'Asc' ? t('board.asc') : t('board.desc')}
          </Button>
        </Space>
      </Card>

      <DndContext sensors={sensors} onDragEnd={(e) => void handleDragEnd(e)}>
        <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(260px, 1fr))', gap: 12 }}>
          {KANBAN_COLUMNS.map((status) => (
            <BoardColumn key={status} status={status} tasks={groups[status]} onOpen={openTask} />
          ))}
        </div>
      </DndContext>

      <TaskModal
        open={modalOpen}
        task={modalTask}
        projectId={projectId}
        workspaceId={selectedId}
        members={members}
        tags={tags}
        canWrite={canWrite}
        onClose={() => {
          setModalOpen(false);
          setModalTask(null);
        }}
        onSaved={() => void fetchTasks()}
      />
    </div>
  );
}