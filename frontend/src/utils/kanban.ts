import type { TaskListDto, WorkflowStatus } from '../api/types';

export const KANBAN_COLUMNS: WorkflowStatus[] = ['Backlog', 'Todo', 'InProgress', 'Done'];

export type TaskGroups = Record<WorkflowStatus, TaskListDto[]>;

/**
 * Groups tasks into the four kanban columns. By default tasks within each column
 * are ordered by orderIndex ascending, ties broken by id (matches backend
 * ThenBy(Id) ordering). With `keepInputOrder`, the order of `tasks` is kept as-is,
 * so a server-side sort (due date, priority, title, ...) stays visible on the board.
 * Pure — unit-testable without a server.
 */
export function groupTasksByStatus(tasks: TaskListDto[], keepInputOrder = false): TaskGroups {
  const groups: TaskGroups = { Backlog: [], Todo: [], InProgress: [], Done: [] };
  for (const task of tasks) {
    if (groups[task.status]) groups[task.status].push(task);
  }
  if (!keepInputOrder) {
    for (const status of KANBAN_COLUMNS) {
      groups[status].sort((a, b) => a.orderIndex - b.orderIndex || a.id - b.id);
    }
  }
  return groups;
}

/**
 * Computes the order index the dragged task should receive when dropped on a
 * column. `targetList` is the destination column's tasks WITHOUT the active
 * task. `overId === null` means "drop on empty space / end of column".
 * Otherwise the task is inserted immediately before the task with overId.
 */
export function computeInsertOrderIndex(
  targetList: TaskListDto[],
  overId: number | null,
): number {
  if (overId == null) return targetList.length; // append to end
  const index = targetList.findIndex((t) => t.id === overId);
  return index < 0 ? targetList.length : index;
}

/**
 * Reindexes a column's tasks to contiguous 0..n-1 order after an optimistic
 * move, returning the updated flat task list. Keeps display consistent with
 * what we send to PATCH /tasks/{id}/move.
 */
export function reindexColumn(
  allTasks: TaskListDto[],
  status: WorkflowStatus,
  orderedIds: number[],
): TaskListDto[] {
  return allTasks.map((task) => {
    if (task.status !== status) return task;
    const pos = orderedIds.indexOf(task.id);
    return pos >= 0 ? { ...task, orderIndex: pos } : task;
  });
}

/** Builds the new ordered id list for a column after moving activeId before/after overId. */
export function reorderColumnIds(
  columnTasks: TaskListDto[],
  activeId: number,
  overId: number | null,
): number[] {
  const ids = columnTasks.filter((t) => t.id !== activeId).map((t) => t.id);
  if (overId == null || !ids.includes(overId)) return [...ids, activeId];
  const index = ids.indexOf(overId);
  ids.splice(index, 0, activeId);
  return ids;
}