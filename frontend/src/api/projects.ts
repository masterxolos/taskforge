import client from './client';
import type { CreateProjectRequest, ProjectDto, UpdateProjectRequest } from './types';

export async function listProjects(workspaceId: number): Promise<ProjectDto[]> {
  const { data } = await client.get<ProjectDto[]>('/projects', { params: { workspaceId } });
  return data;
}

export async function getProject(id: number): Promise<ProjectDto> {
  const { data } = await client.get<ProjectDto>(`/projects/${id}`);
  return data;
}

export async function createProject(request: CreateProjectRequest): Promise<ProjectDto> {
  const { data } = await client.post<ProjectDto>('/projects', request);
  return data;
}

export async function updateProject(id: number, request: UpdateProjectRequest): Promise<ProjectDto> {
  const { data } = await client.put<ProjectDto>(`/projects/${id}`, request);
  return data;
}

export async function deleteProject(id: number): Promise<void> {
  await client.delete(`/projects/${id}`);
}