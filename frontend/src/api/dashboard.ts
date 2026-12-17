import client from './client';
import type { DashboardStatsDto } from './types';

export async function getDashboardStats(workspaceId: number): Promise<DashboardStatsDto> {
  const { data } = await client.get<DashboardStatsDto>('/dashboard/stats', { params: { workspaceId } });
  return data;
}