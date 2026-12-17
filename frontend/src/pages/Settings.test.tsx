import { beforeEach, describe, expect, it, vi } from 'vitest';
import { render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import type { ImportPreviewDto, ImportResultDto, ProjectDto, WorkspaceDto } from '../api/types';

// ---------- Module mocks (must be declared before importing the page) ----------

const listProjectsMock = vi.fn();
vi.mock('../api/projects', () => ({
  listProjects: (...args: unknown[]) => listProjectsMock(...args),
}));

const exportProjectMock = vi.fn();
const previewImportMock = vi.fn();
const runImportMock = vi.fn();
const triggerDownloadMock = vi.fn();
vi.mock('../api/importExport', () => ({
  exportProject: (...args: unknown[]) => exportProjectMock(...args),
  previewImport: (...args: unknown[]) => previewImportMock(...args),
  runImport: (...args: unknown[]) => runImportMock(...args),
  triggerDownload: (...args: unknown[]) => triggerDownloadMock(...args),
}));

const changeAppLanguageMock = vi.fn();
vi.mock('../i18n', async (importOriginal) => {
  const actual = await importOriginal<typeof import('../i18n')>();
  return { ...actual, changeAppLanguage: (...args: unknown[]) => changeAppLanguageMock(...args) };
});

const workspace: WorkspaceDto = {
  id: 7,
  name: 'Test Workspace',
  ownerId: 1,
  ownerDisplayName: 'Owner',
  createdAt: '2026-01-01T00:00:00Z',
  myRole: 'Admin',
  memberCount: 1,
};

vi.mock('../context/WorkspaceContext', () => ({
  useWorkspaces: () => ({
    workspaces: [workspace],
    selectedId: workspace.id,
    selectedWorkspace: workspace,
    selectWorkspace: vi.fn(),
    loading: false,
    error: null,
    refresh: vi.fn(),
    createWorkspace: vi.fn(),
  }),
}));

import SettingsPage from './Settings';

const project: ProjectDto = {
  id: 5,
  workspaceId: 7,
  name: 'Testes',
  color: '#1677ff',
  status: 'Active',
  createdAt: '2026-01-01T00:00:00Z',
  updatedAt: '2026-01-01T00:00:00Z',
  totalTasks: 3,
  doneTasks: 1,
};

function renderSettings() {
  return render(<SettingsPage />);
}

beforeEach(() => {
  vi.clearAllMocks();
  localStorage.clear();
  listProjectsMock.mockResolvedValue([project]);
});

describe('SettingsPage — language', () => {
  it('renders the three sections and the current language', async () => {
    renderSettings();
    expect(await screen.findByRole('heading', { name: 'Settings' })).toBeInTheDocument();
    expect(screen.getByText('Language')).toBeInTheDocument();
    expect(screen.getByText('Export')).toBeInTheDocument();
    expect(screen.getByText(/Import from Jira/)).toBeInTheDocument();
  });

  it('calls changeAppLanguage when a different language is picked', async () => {
    const user = userEvent.setup();
    renderSettings();

    const select = await screen.findByRole('combobox', { name: 'Language' });
    await user.click(select);
    const option = await screen.findByText('Türkçe');
    await user.click(option);

    expect(changeAppLanguageMock).toHaveBeenCalledWith('tr');
  });
});

describe('SettingsPage — export', () => {
  it('downloads CSV via the API and triggers a browser download', async () => {
    const user = userEvent.setup();
    const blob = new Blob(['a,b'], { type: 'text/csv' });
    exportProjectMock.mockResolvedValue({ blob, fileName: 'testes-5-export.csv' });

    renderSettings();
    const csvButton = await screen.findByRole('button', { name: /Download CSV/ });
    await waitFor(() => expect(csvButton).toBeEnabled());
    await user.click(csvButton);

    expect(exportProjectMock).toHaveBeenCalledWith(5, 'csv');
    expect(triggerDownloadMock).toHaveBeenCalledWith(blob, 'testes-5-export.csv');
  });

  it('downloads JSON when the JSON button is clicked', async () => {
    const user = userEvent.setup();
    exportProjectMock.mockResolvedValue({ blob: new Blob(['{}']), fileName: 'testes-5-export.json' });

    renderSettings();
    const jsonButton = await screen.findByRole('button', { name: /Download JSON/ });
    await waitFor(() => expect(jsonButton).toBeEnabled());
    await user.click(jsonButton);

    expect(exportProjectMock).toHaveBeenCalledWith(5, 'json');
  });
});

describe('SettingsPage — import', () => {
  const csvContent = 'Summary,Status\nFoo,Done';

  async function uploadCsv(user: ReturnType<typeof userEvent.setup>) {
    const file = new File([csvContent], 'jira.csv', { type: 'text/csv' });
    const input = document.querySelector('input[type="file"]') as HTMLInputElement;
    expect(input).toBeTruthy();
    await user.upload(input, file);
  }

  it('rejects non-CSV files with an error message', async () => {
    // applyAccept:false — user-event varsayılan olarak accept=".csv" ile eşleşmeyen dosyaları sessizce eler.
    const user = userEvent.setup({ applyAccept: false });
    renderSettings();
    await screen.findByRole('button', { name: /Download CSV/ }); // wait for projects load

    const txt = new File(['hello'], 'notes.txt', { type: 'text/plain' });
    const input = document.querySelector('input[type="file"]') as HTMLInputElement;
    await user.upload(input, txt);

    expect(await screen.findByText('Please choose a .csv file.')).toBeInTheDocument();
  });

  it('previews the parsed CSV and shows the detected source + mapping', async () => {
    const user = userEvent.setup();
    const preview: ImportPreviewDto = {
      source: 'Jira',
      mapping: { title: 'Summary', description: null, status: 'Status', priority: null, assignee: null, labels: null, dueDate: null },
      rowCount: 1,
      sampleRows: [{ Summary: 'Foo', Status: 'Done' }],
      warnings: [],
    };
    previewImportMock.mockResolvedValue(preview);

    renderSettings();
    await screen.findByRole('button', { name: /Download CSV/ });
    await uploadCsv(user);

    expect(await screen.findByText(/jira\.csv/)).toBeInTheDocument();
    const previewButton = screen.getByRole('button', { name: /Preview/ });
    await user.click(previewButton);

    expect(await screen.findByText('Detected source: Jira')).toBeInTheDocument();
    expect(screen.getByText('1 data row(s) found.')).toBeInTheDocument();
    // Mapping rows: Title → Summary, Status → Status (Summary also appears in the sample table).
    expect(screen.getAllByText('Summary').length).toBeGreaterThan(0);
  });

  it('runs the import and shows the result summary', async () => {
    const user = userEvent.setup();
    previewImportMock.mockResolvedValue({
      source: 'Generic',
      mapping: { title: 'Title', description: null, status: null, priority: null, assignee: null, labels: null, dueDate: null },
      rowCount: 1,
      sampleRows: [{ Title: 'Foo' }],
      warnings: [],
    });
    const result: ImportResultDto = { created: 1, skipped: 0, unmatchedAssignees: 0, tagsCreated: 2, errors: [] };
    runImportMock.mockResolvedValue(result);

    renderSettings();
    await screen.findByRole('button', { name: /Download CSV/ });
    await uploadCsv(user);
    await user.click(screen.getByRole('button', { name: /Preview/ }));
    await screen.findByText('Detected source: Generic');

    const importButton = screen.getByRole('button', { name: /Import/ });
    await waitFor(() => expect(importButton).toBeEnabled());
    await user.click(importButton);

    expect(runImportMock).toHaveBeenCalledWith({
      workspaceId: 7,
      projectId: 5,
      fileName: 'jira.csv',
      content: csvContent,
    });
    expect(
      await screen.findByText('1 created · 0 skipped · 0 unmatched assignees · 2 tags created'),
    ).toBeInTheDocument();
  });
});