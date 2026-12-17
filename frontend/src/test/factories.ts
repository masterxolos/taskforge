import type { TaskListDto } from '../api/types';

let nextId = 1000;

/** Builds a TaskListDto fixture with sensible defaults. */
export function makeTask(overrides: Partial<TaskListDto> = {}): TaskListDto {
  return {
    id: nextId++,
    projectId: 1,
    title: 'Test task',
    description: null,
    status: 'Todo',
    priority: 'Medium',
    orderIndex: 0,
    assigneeId: null,
    assigneeName: null,
    dueDate: null,
    createdAt: '2026-01-01T00:00:00Z',
    updatedAt: '2026-01-01T00:00:00Z',
    tags: [],
    subtaskTotal: 0,
    subtaskCompleted: 0,
    ...overrides,
  };
}