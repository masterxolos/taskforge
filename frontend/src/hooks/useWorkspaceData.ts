import { useCallback, useEffect, useState } from 'react';
import * as workspacesApi from '../api/workspaces';
import * as tagsApi from '../api/tags';
import type { TagDto, WorkspaceMemberDto } from '../api/types';

interface WorkspaceData {
  members: WorkspaceMemberDto[];
  tags: TagDto[];
  loading: boolean;
  reload: () => Promise<void>;
}

/** Loads workspace members + tags together (used by Board/Calendar/TaskModal). */
export function useWorkspaceData(workspaceId: number | null): WorkspaceData {
  const [members, setMembers] = useState<WorkspaceMemberDto[]>([]);
  const [tags, setTags] = useState<TagDto[]>([]);
  const [loading, setLoading] = useState(false);

  const reload = useCallback(async () => {
    if (workspaceId == null) {
      setMembers([]);
      setTags([]);
      return;
    }
    setLoading(true);
    try {
      const [memberList, tagList] = await Promise.all([
        workspacesApi.listMembers(workspaceId),
        tagsApi.listTags(workspaceId),
      ]);
      setMembers(memberList);
      setTags(tagList);
    } catch {
      // surfaced by callers that need it; keep empty lists otherwise
    } finally {
      setLoading(false);
    }
  }, [workspaceId]);

  useEffect(() => {
    void reload();
  }, [reload]);

  return { members, tags, loading, reload };
}