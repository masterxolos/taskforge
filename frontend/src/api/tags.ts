import client from './client';
import type { CreateTagRequest, ResolveTagsRequest, TagDto, UpdateTagRequest } from './types';

export async function listTags(workspaceId: number): Promise<TagDto[]> {
  const { data } = await client.get<TagDto[]>('/tags', { params: { workspaceId } });
  return data;
}

export async function createTag(request: CreateTagRequest): Promise<TagDto> {
  const { data } = await client.post<TagDto>('/tags', request);
  return data;
}

/** Adları çözer: mevcut etiketleri döner, yenileri oluşturur (virgülle serbest giriş için). */
export async function resolveTags(request: ResolveTagsRequest): Promise<TagDto[]> {
  const { data } = await client.post<TagDto[]>('/tags/resolve', request);
  return data;
}

export async function updateTag(id: number, request: UpdateTagRequest): Promise<TagDto> {
  const { data } = await client.put<TagDto>(`/tags/${id}`, request);
  return data;
}

export async function deleteTag(id: number): Promise<void> {
  await client.delete(`/tags/${id}`);
}