import { createContext, useCallback, useContext, useEffect, useMemo, useState } from 'react';
import type { ReactNode } from 'react';
import * as workspacesApi from '../api/workspaces';
import { WORKSPACE_KEY } from '../api/client';
import type { WorkspaceDto } from '../api/types';

interface WorkspaceContextValue {
  workspaces: WorkspaceDto[];
  selectedId: number | null;
  selectedWorkspace: WorkspaceDto | null;
  loading: boolean;
  error: string | null;
  selectWorkspace: (id: number) => void;
  refresh: () => Promise<void>;
  createWorkspace: (name: string, description?: string) => Promise<WorkspaceDto>;
}

const WorkspaceContext = createContext<WorkspaceContextValue | null>(null);

export function WorkspaceProvider({ children }: { children: ReactNode }) {
  const [workspaces, setWorkspaces] = useState<WorkspaceDto[]>([]);
  const [selectedId, setSelectedId] = useState<number | null>(() => {
    try {
      const raw = localStorage.getItem(WORKSPACE_KEY);
      return raw ? Number(raw) : null;
    } catch {
      return null;
    }
  });
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);

  const refresh = useCallback(async () => {
    setLoading(true);
    setError(null);
    try {
      const list = await workspacesApi.listWorkspaces();
      setWorkspaces(list);
      setSelectedId((prev) => {
        if (prev != null && list.some((w) => w.id === prev)) return prev;
        return list.length > 0 ? list[0].id : null;
      });
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to load workspaces');
    } finally {
      setLoading(false);
    }
  }, []);

  useEffect(() => {
    void refresh();
  }, [refresh]);

  // Persist selection.
  useEffect(() => {
    try {
      if (selectedId != null) localStorage.setItem(WORKSPACE_KEY, String(selectedId));
      else localStorage.removeItem(WORKSPACE_KEY);
    } catch {
      // ignore
    }
  }, [selectedId]);

  const selectWorkspace = useCallback((id: number) => setSelectedId(id), []);

  const createWorkspace = useCallback(async (name: string, description?: string) => {
    const created = await workspacesApi.createWorkspace({ name, description });
    setWorkspaces((prev) => [...prev, created]);
    setSelectedId(created.id);
    return created;
  }, []);

  const selectedWorkspace = useMemo(
    () => workspaces.find((w) => w.id === selectedId) ?? null,
    [workspaces, selectedId],
  );

  const value = useMemo<WorkspaceContextValue>(
    () => ({
      workspaces,
      selectedId,
      selectedWorkspace,
      loading,
      error,
      selectWorkspace,
      refresh,
      createWorkspace,
    }),
    [workspaces, selectedId, selectedWorkspace, loading, error, selectWorkspace, refresh, createWorkspace],
  );

  return <WorkspaceContext.Provider value={value}>{children}</WorkspaceContext.Provider>;
}

export function useWorkspaces(): WorkspaceContextValue {
  const ctx = useContext(WorkspaceContext);
  if (!ctx) throw new Error('useWorkspaces must be used within WorkspaceProvider');
  return ctx;
}