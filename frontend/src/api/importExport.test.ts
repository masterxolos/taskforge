import { beforeEach, describe, expect, it, vi } from 'vitest';

const getMock = vi.fn();
vi.mock('./client', () => ({
  default: { get: (...args: unknown[]) => getMock(...args) },
}));

import { exportProject, fileNameFromDisposition, triggerDownload } from './importExport';

describe('fileNameFromDisposition', () => {
  it('extracts a plain filename', () => {
    expect(fileNameFromDisposition('attachment; filename=proj-5-export.csv', 'fallback')).toBe('proj-5-export.csv');
  });

  it('handles quoted and RFC 5987 (UTF-8\'\') encoded values', () => {
    expect(fileNameFromDisposition("attachment; filename=\"my export.json\"", 'f')).toBe('my export.json');
    expect(fileNameFromDisposition("attachment; filename*=UTF-8''turkiye-projesi.csv", 'f')).toBe(
      'turkiye-projesi.csv',
    );
  });

  it('falls back when the header is missing or malformed', () => {
    expect(fileNameFromDisposition(undefined, 'fallback.csv')).toBe('fallback.csv');
    expect(fileNameFromDisposition('attachment', 'fallback.csv')).toBe('fallback.csv');
  });
});

describe('exportProject', () => {
  beforeEach(() => {
    getMock.mockReset();
  });

  it('requests the blob with the format param and returns blob + server filename', async () => {
    const blob = new Blob(['a,b'], { type: 'text/csv' });
    getMock.mockResolvedValue({
      data: blob,
      headers: { 'content-disposition': 'attachment; filename=testes-5-export.csv' },
    });

    const result = await exportProject(5, 'csv');

    expect(getMock).toHaveBeenCalledWith('/projects/5/export', { params: { format: 'csv' }, responseType: 'blob' });
    expect(result.blob).toBe(blob);
    expect(result.fileName).toBe('testes-5-export.csv');
  });

  it('uses a generated fallback name when the server sends no disposition', async () => {
    getMock.mockResolvedValue({ data: new Blob(['{}']), headers: {} });

    const result = await exportProject(9, 'json');

    expect(result.fileName).toBe('project-9-export.json');
  });
});

describe('triggerDownload', () => {
  it('creates an object URL and clicks a temporary anchor', () => {
    const createObjectURL = vi.fn(() => 'blob:mock-url');
    const revokeObjectURL = vi.fn();
    URL.createObjectURL = createObjectURL;
    URL.revokeObjectURL = revokeObjectURL;

    const clickSpy = vi.spyOn(HTMLAnchorElement.prototype, 'click').mockImplementation(() => {});
    triggerDownload(new Blob(['x']), 'file.csv');

    expect(createObjectURL).toHaveBeenCalled();
    expect(clickSpy).toHaveBeenCalledTimes(1);
    // The anchor is removed from the DOM right after the click.
    expect(document.querySelectorAll('a[download]').length).toBe(0);
    clickSpy.mockRestore();
  });
});