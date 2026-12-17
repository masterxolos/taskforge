// TypeScript mirrors of the backend DTOs (JSON is camelCase, enums as strings).

export type WorkflowStatus = 'Backlog' | 'Todo' | 'InProgress' | 'Done';
export type TaskPriority = 'Low' | 'Medium' | 'High' | 'Urgent';
export type WorkspaceRole = 'Admin' | 'Member' | 'Viewer';
export type ProjectStatus = 'Active' | 'Paused' | 'Completed';

export type ActivityAction =
  | 'WorkspaceCreated'
  | 'WorkspaceUpdated'
  | 'WorkspaceDeleted'
  | 'MemberAdded'
  | 'MemberRemoved'
  | 'MemberRoleChanged'
  | 'ProjectCreated'
  | 'ProjectUpdated'
  | 'ProjectDeleted'
  | 'TaskCreated'
  | 'TaskUpdated'
  | 'TaskDeleted'
  | 'TaskMoved'
  | 'SubtaskAdded'
  | 'SubtaskUpdated'
  | 'SubtaskDeleted'
  | 'DependencyAdded'
  | 'DependencyRemoved'
  | 'CommentAdded'
  | 'CommentDeleted'
  | 'TagCreated'
  | 'TagDeleted'
  | 'TaskImported';

export interface UserDto {
  id: number;
  email: string;
  displayName: string;
  /** Profil fotoğrafı — base64 data URL (data:image/...); null/yok → foto yok. */
  avatar?: string | null;
}

export interface AuthResponse {
  token: string;
  expiresAt: string;
  user: UserDto;
}

export interface PagedResult<T> {
  items: T[];
  totalCount: number;
  page: number;
  pageSize: number;
  totalPages: number;
}

// ---------- Workspaces ----------

export interface WorkspaceDto {
  id: number;
  name: string;
  description?: string | null;
  ownerId: number;
  ownerDisplayName: string;
  createdAt: string;
  myRole: WorkspaceRole;
  memberCount: number;
}

export interface CreateWorkspaceRequest {
  name: string;
  description?: string | null;
}

export interface UpdateWorkspaceRequest {
  name: string;
  description?: string | null;
}

export interface WorkspaceMemberDto {
  userId: number;
  email: string;
  displayName: string;
  role: WorkspaceRole;
  joinedAt: string;
}

export interface AddMemberRequest {
  email: string;
  role: WorkspaceRole;
}

export interface UpdateMemberRequest {
  role: WorkspaceRole;
}

// ---------- Projects ----------

export interface ProjectDto {
  id: number;
  workspaceId: number;
  name: string;
  description?: string | null;
  color: string;
  status: ProjectStatus;
  createdAt: string;
  updatedAt: string;
  totalTasks: number;
  doneTasks: number;
}

export interface CreateProjectRequest {
  workspaceId: number;
  name: string;
  description?: string | null;
  color?: string | null;
}

export interface UpdateProjectRequest {
  name?: string | null;
  description?: string | null;
  color?: string | null;
  status?: ProjectStatus | null;
}

// ---------- Tasks ----------

export interface TagDto {
  id: number;
  name: string;
  color: string;
  taskCount?: number;
}

export interface CreateTagRequest {
  workspaceId: number;
  name: string;
  color?: string | null;
}

export interface UpdateTagRequest {
  name: string;
  color?: string | null;
}

/** Etiket adlarını çözer: var olanları döner, olmayanları oluşturur (idempotent). */
export interface ResolveTagsRequest {
  workspaceId: number;
  names: string[];
}

export interface SubtaskDto {
  id: number;
  taskItemId: number;
  title: string;
  isCompleted: boolean;
  createdAt: string;
}

export interface DependencyDto {
  id: number;
  taskId: number;
  dependsOnTaskId: number;
  dependsOnTitle: string;
  dependsOnStatus: WorkflowStatus;
}

export interface CommentDto {
  id: number;
  taskItemId: number;
  authorId: number;
  authorDisplayName: string;
  content: string;
  createdAt: string;
}

export interface TaskListDto {
  id: number;
  projectId: number;
  title: string;
  description?: string | null;
  status: WorkflowStatus;
  priority: TaskPriority;
  orderIndex: number;
  assigneeId?: number | null;
  assigneeName?: string | null;
  dueDate?: string | null;
  createdAt: string;
  updatedAt: string;
  tags: TagDto[];
  subtaskTotal: number;
  subtaskCompleted: number;
}

export interface TaskDetailDto extends Omit<TaskListDto, 'subtaskTotal' | 'subtaskCompleted'> {
  subtasks: SubtaskDto[];
  dependsOn: DependencyDto[];
}

export interface CreateTaskRequest {
  projectId: number;
  title: string;
  description?: string | null;
  status?: WorkflowStatus;
  priority?: TaskPriority;
  assigneeId?: number | null;
  dueDate?: string | null;
  tagIds?: number[] | null;
}

export interface UpdateTaskRequest {
  title?: string | null;
  description?: string | null;
  status?: WorkflowStatus | null;
  priority?: TaskPriority | null;
  assigneeId?: number | null;
  dueDate?: string | null;
  tagIds?: number[] | null;
}

export interface MoveTaskRequest {
  status: WorkflowStatus;
  orderIndex?: number | null;
}

export type TaskSortField = 'OrderIndex' | 'CreatedAt' | 'DueDate' | 'Priority' | 'Title';
export type SortDirection = 'Asc' | 'Desc';

export interface CreateSubtaskRequest {
  title: string;
}

export interface UpdateSubtaskRequest {
  title: string;
  isCompleted: boolean;
}

export interface AddDependencyRequest {
  dependsOnTaskId: number;
}

export interface CreateCommentRequest {
  content: string;
}

// ---------- Activity / Dashboard ----------

export interface ActivityLogDto {
  id: number;
  action: ActivityAction;
  details?: string | null;
  userId: number;
  userDisplayName: string;
  projectId?: number | null;
  taskId?: number | null;
  taskTitle?: string | null;
  createdAt: string;
}

export interface ProjectProgressDto {
  id: number;
  name: string;
  color: string;
  totalTasks: number;
  doneTasks: number;
  progressPercent: number;
}

export interface DashboardStatsDto {
  totalTasks: number;
  doneTasks: number;
  overdueCount: number;
  dueSoonCount: number;
  completedLast7Days: number;
  myOpenTaskCount: number;
  tasksByStatus: Record<string, number>;
  tasksByPriority: Record<string, number>;
  projects: ProjectProgressDto[];
  recentActivity: ActivityLogDto[];
}

// ---------- Import (Jira/Trello/Linear/Asana CSV) ----------

export type ImportSource = 'Jira' | 'Trello' | 'Linear' | 'Asana' | 'Generic';

export interface ImportMappingDto {
  title?: string | null;
  description?: string | null;
  status?: string | null;
  priority?: string | null;
  assignee?: string | null;
  labels?: string | null;
  dueDate?: string | null;
}

export interface ImportPreviewDto {
  source: ImportSource;
  mapping: ImportMappingDto;
  rowCount: number;
  sampleRows: Record<string, string>[];
  warnings: string[];
}

export interface ImportRequestDto {
  workspaceId: number;
  projectId: number;
  fileName?: string | null;
  content: string;
}

export interface ImportResultDto {
  created: number;
  skipped: number;
  unmatchedAssignees: number;
  tagsCreated: number;
  errors: string[];
}