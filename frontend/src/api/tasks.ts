import client from './client';
import type {
  AddDependencyRequest,
  CommentDto,
  CreateCommentRequest,
  CreateSubtaskRequest,
  CreateTaskRequest,
  DependencyDto,
  MoveTaskRequest,
  PagedResult,
  SortDirection,
  SubtaskDto,
  TaskDetailDto,
  TaskListDto,
  TaskSortField,
  UpdateSubtaskRequest,
  UpdateTaskRequest,
  WorkflowStatus,
} from './types';

// ---------- Query building (pure, testable) ----------

export interface TaskQuery {
  projectId: number;
  status?: WorkflowStatus[];
  priority?: string[];
  assigneeId?: number | null;
  tagIds?: number[];
  search?: string;
  sortBy?: TaskSortField;
  sortDir?: SortDirection;
  page?: number;
  pageSize?: number;
}

/**
 * Builds the query string for GET /api/tasks. Arrays are repeated
 * (status=Todo&status=Done) which ASP.NET Core binds to array parameters.
 * Empty/undefined values are omitted so backend defaults apply.
 */
export function buildTaskQuery(query: TaskQuery): string {
  const params = new URLSearchParams();
  params.set('projectId', String(query.projectId));

  for (const s of query.status ?? []) params.append('status', s);
  for (const p of query.priority ?? []) params.append('priority', p);
  for (const t of query.tagIds ?? []) params.append('tagIds', String(t));

  if (query.assigneeId != null) params.set('assigneeId', String(query.assigneeId));

  const search = query.search?.trim();
  if (search) params.set('search', search);

  if (query.sortBy) params.set('sortBy', query.sortBy);
  if (query.sortDir) params.set('sortDir', query.sortDir);
  if (query.page != null) params.set('page', String(query.page));
  if (query.pageSize != null) params.set('pageSize', String(query.pageSize));

  return params.toString();
}

// ---------- Endpoints ----------

export async function listTasks(query: TaskQuery): Promise<PagedResult<TaskListDto>> {
  const qs = buildTaskQuery(query);
  const { data } = await client.get<PagedResult<TaskListDto>>(`/tasks?${qs}`);
  return data;
}

/** Page size the backend accepts at most (TasksController.MaxPageSize). */
const MAX_PAGE_SIZE = 100;

/**
 * Fetches every page of GET /api/tasks for the query. The board, calendar and dependency picker need all
 * tasks of a project; a single page silently dropped everything after the first 100.
 */
export async function listAllTasks(query: Omit<TaskQuery, 'page' | 'pageSize'>): Promise<TaskListDto[]> {
  const all: TaskListDto[] = [];
  for (let page = 1; ; page++) {
    const result = await listTasks({ ...query, page, pageSize: MAX_PAGE_SIZE });
    all.push(...result.items);
    if (result.items.length === 0 || page >= result.totalPages) break;
  }
  return all;
}

export async function getTask(id: number): Promise<TaskDetailDto> {
  const { data } = await client.get<TaskDetailDto>(`/tasks/${id}`);
  return data;
}

export async function createTask(request: CreateTaskRequest): Promise<TaskDetailDto> {
  const { data } = await client.post<TaskDetailDto>('/tasks', request);
  return data;
}

export async function updateTask(id: number, request: UpdateTaskRequest): Promise<TaskDetailDto> {
  const { data } = await client.put<TaskDetailDto>(`/tasks/${id}`, request);
  return data;
}

export async function deleteTask(id: number): Promise<void> {
  await client.delete(`/tasks/${id}`);
}

export async function moveTask(id: number, request: MoveTaskRequest): Promise<TaskDetailDto> {
  const { data } = await client.patch<TaskDetailDto>(`/tasks/${id}/move`, request);
  return data;
}

// ---------- Subtasks ----------

export async function createSubtask(taskId: number, request: CreateSubtaskRequest): Promise<SubtaskDto> {
  const { data } = await client.post<SubtaskDto>(`/tasks/${taskId}/subtasks`, request);
  return data;
}

export async function updateSubtask(subtaskId: number, request: UpdateSubtaskRequest): Promise<SubtaskDto> {
  const { data } = await client.put<SubtaskDto>(`/subtasks/${subtaskId}`, request);
  return data;
}

export async function deleteSubtask(subtaskId: number): Promise<void> {
  await client.delete(`/subtasks/${subtaskId}`);
}

// ---------- Dependencies ----------

export async function addDependency(taskId: number, dependsOnTaskId: number): Promise<DependencyDto> {
  const request: AddDependencyRequest = { dependsOnTaskId };
  const { data } = await client.post<DependencyDto>(`/tasks/${taskId}/dependencies`, request);
  return data;
}

export async function deleteDependency(dependencyId: number): Promise<void> {
  await client.delete(`/dependencies/${dependencyId}`);
}

// ---------- Comments ----------

export async function listComments(taskId: number): Promise<CommentDto[]> {
  const { data } = await client.get<CommentDto[]>(`/tasks/${taskId}/comments`);
  return data;
}

export async function addComment(taskId: number, content: string): Promise<CommentDto> {
  const request: CreateCommentRequest = { content };
  const { data } = await client.post<CommentDto>(`/tasks/${taskId}/comments`, request);
  return data;
}

export async function deleteComment(commentId: number): Promise<void> {
  await client.delete(`/comments/${commentId}`);
}