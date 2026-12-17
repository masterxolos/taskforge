import client from './client';
import type { ImportPreviewDto, ImportRequestDto, ImportResultDto } from './types';

/** CSV'yi analiz eder: algılanan kaynak, kolon eşlemesi, satır sayısı ve örnekler. */
export async function previewImport(request: ImportRequestDto): Promise<ImportPreviewDto> {
  const { data } = await client.post<ImportPreviewDto>('/import/preview', request);
  return data;
}

/** CSV'deki görevleri hedef projeye aktarır (Admin/Member). */
export async function runImport(request: ImportRequestDto): Promise<ImportResultDto> {
  const { data } = await client.post<ImportResultDto>('/import', request);
  return data;
}

/** Proje görevlerini indirir: format=csv → düz tablo, format=json → tam yapı. */
export async function exportProject(
  projectId: number,
  format: 'csv' | 'json',
): Promise<{ blob: Blob; fileName: string }> {
  const response = await client.get(`/projects/${projectId}/export`, {
    params: { format },
    responseType: 'blob',
  });
  const disposition = (response.headers?.['content-disposition'] as string | undefined) ?? undefined;
  const fallback = `project-${projectId}-export.${format}`;
  return { blob: response.data as Blob, fileName: fileNameFromDisposition(disposition, fallback) };
}

/** Content-Disposition başlığındaki dosya adını çıkarır; yoksa üretilen adı kullanır. */
export function fileNameFromDisposition(disposition: string | undefined, fallback: string): string {
  if (!disposition) return fallback;
  const match = /filename\*?=(?:UTF-8'')?"?([^";]+)"?/i.exec(disposition);
  return match?.[1] ?? fallback;
}

/** Blob'u tarayıcıda indirme tetikler (object URL + geçici anchor). */
export function triggerDownload(blob: Blob, fileName: string): void {
  const url = URL.createObjectURL(blob);
  const anchor = document.createElement('a');
  anchor.href = url;
  anchor.download = fileName;
  document.body.appendChild(anchor);
  anchor.click();
  anchor.remove();
  // Navigasyon sonrası GC'nin URL'i serbest bırakması için kısa gecikme.
  window.setTimeout(() => URL.revokeObjectURL(url), 10_000);
}