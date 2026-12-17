import { describe, expect, it } from 'vitest';
import type { TaskListDto, WorkflowStatus } from '../api/types';
import { makeTask } from '../test/factories';
import { KANBAN_COLUMNS, computeInsertOrderIndex, groupTasksByStatus, reorderColumnIds, reindexColumn } from './kanban';

function task(status: WorkflowStatus, orderIndex: number, id?: number): TaskListDto {
  return makeTask({ status, orderIndex, ...(id != null ? { id } : {}) });
}

describe('groupTasksByStatus', () => {
  it('groups tasks into the four columns and sorts by orderIndex then id', () => {
    const a = task('Todo', 2, 10);
    const b = task('Todo', 0, 20);
    const c = task('Todo', 0, 5); // same orderIndex as b → lower id first
    const d = task('Done', 0, 30);

    const groups = groupTasksByStatus([a, b, c, d]);

    expect(groups.Todo.map((t) => t.id)).toEqual([5, 20, 10]);
    expect(groups.Done.map((t) => t.id)).toEqual([30]);
    expect(groups.Backlog).toHaveLength(0);
    expect(groups.InProgress).toHaveLength(0);
  });

  it('returns empty arrays for every column when there are no tasks', () => {
    const groups = groupTasksByStatus([]);
    for (const status of KANBAN_COLUMNS) {
      expect(groups[status]).toEqual([]);
    }
  });
});

describe('computeInsertOrderIndex', () => {
  const column = [task('Todo', 0, 1), task('Todo', 1, 2), task('Todo', 2, 3)];

  it('appends to the end when overId is null', () => {
    expect(computeInsertOrderIndex(column, null)).toBe(3);
  });

  it('inserts before the target task', () => {
    expect(computeInsertOrderIndex(column, 2)).toBe(1); // before id=2 → index 1
    expect(computeInsertOrderIndex(column, 1)).toBe(0); // before first → index 0
  });

  it('falls back to end for an unknown target id', () => {
    expect(computeInsertOrderIndex(column, 999)).toBe(3);
  });
});

describe('reorderColumnIds + reindexColumn (optimistic drag-drop)', () => {
  it('moves a task to the end of its column and produces contiguous indices', () => {
    const tasks = [task('Todo', 0, 1), task('Todo', 1, 2), task('Todo', 2, 3)];

    // Drag id=1 onto empty space (end of column).
    const orderedIds = reorderColumnIds(tasks, 1, null);
    expect(orderedIds).toEqual([2, 3, 1]);

    const reordered = reindexColumn(tasks, 'Todo', orderedIds);
    const todoTasks = reordered.filter((t) => t.status === 'Todo').sort((a, b) => a.orderIndex - b.orderIndex);
    expect(todoTasks.map((t) => t.id)).toEqual([2, 3, 1]);
    expect(todoTasks.map((t) => t.orderIndex)).toEqual([0, 1, 2]);
  });

  it('inserts before the drop target when reordering within a column', () => {
    const tasks = [task('Todo', 0, 1), task('Todo', 1, 2), task('Todo', 2, 3)];

    // Drag id=3 onto id=1 → new order [3, 1, 2].
    const orderedIds = reorderColumnIds(tasks, 3, 1);
    expect(orderedIds).toEqual([3, 1, 2]);

    const reordered = reindexColumn(tasks, 'Todo', orderedIds);
    const todoTasks = reordered.filter((t) => t.status === 'Todo').sort((a, b) => a.orderIndex - b.orderIndex);
    expect(todoTasks.map((t) => t.id)).toEqual([3, 1, 2]);
  });

  it('does not touch tasks in other columns', () => {
    const tasks = [task('Todo', 0, 1), task('Done', 0, 2)];
    const reordered = reindexColumn(tasks, 'Todo', [1]);
    expect(reordered.find((t) => t.id === 2)?.orderIndex).toBe(0); // untouched
  });
});
describe('groupTasksByStatus with keepInputOrder', () => {
  it('keeps the server order inside each column (e.g. sorted by due date)', () => {
    const a = task('Todo', 0, 1);
    const b = task('Todo', 1, 2);
    const c = task('Todo', 2, 3);
    const d = task('Done', 0, 4);

    const groups = groupTasksByStatus([c, d, a, b], true);

    expect(groups.Todo.map((t) => t.id)).toEqual([3, 1, 2]);
    expect(groups.Done.map((t) => t.id)).toEqual([4]);
  });

  it('still sorts by orderIndex when keepInputOrder is false', () => {
    const a = task('Todo', 1, 1);
    const b = task('Todo', 0, 2);
    expect(groupTasksByStatus([a, b], false).Todo.map((t) => t.id)).toEqual([2, 1]);
  });
});
