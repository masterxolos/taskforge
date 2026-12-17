import client from './client';
import type { ActivityLogDto, PagedResult } from './types';

export async function listActivity(
  workspaceId: number,
  page = 1,
  pageSize = 20,
): Promise<PagedResult<ActivityLogDto>> {
  const { data } = await client.get<PagedResult<ActivityLogDto>>(`/workspaces/${workspaceId}/activity`, {
    params: { page, pageSize },
  });
  return data;
}