import client from './client';
import type {
  AddMemberRequest,
  CreateWorkspaceRequest,
  UpdateWorkspaceRequest,
  WorkspaceDto,
  WorkspaceMemberDto,
  WorkspaceRole,
} from './types';

export async function listWorkspaces(): Promise<WorkspaceDto[]> {
  const { data } = await client.get<WorkspaceDto[]>('/workspaces');
  return data;
}

export async function createWorkspace(request: CreateWorkspaceRequest): Promise<WorkspaceDto> {
  const { data } = await client.post<WorkspaceDto>('/workspaces', request);
  return data;
}

export async function updateWorkspace(id: number, request: UpdateWorkspaceRequest): Promise<WorkspaceDto> {
  const { data } = await client.put<WorkspaceDto>(`/workspaces/${id}`, request);
  return data;
}

export async function deleteWorkspace(id: number): Promise<void> {
  await client.delete(`/workspaces/${id}`);
}

// ---------- Members ----------

export async function listMembers(workspaceId: number): Promise<WorkspaceMemberDto[]> {
  const { data } = await client.get<WorkspaceMemberDto[]>(`/workspaces/${workspaceId}/members`);
  return data;
}

export async function addMember(workspaceId: number, request: AddMemberRequest): Promise<WorkspaceMemberDto> {
  const { data } = await client.post<WorkspaceMemberDto>(`/workspaces/${workspaceId}/members`, request);
  return data;
}

export async function updateMemberRole(
  workspaceId: number,
  userId: number,
  role: WorkspaceRole,
): Promise<WorkspaceMemberDto> {
  const { data } = await client.put<WorkspaceMemberDto>(`/workspaces/${workspaceId}/members/${userId}`, { role });
  return data;
}

export async function removeMember(workspaceId: number, userId: number): Promise<void> {
  await client.delete(`/workspaces/${workspaceId}/members/${userId}`);
}