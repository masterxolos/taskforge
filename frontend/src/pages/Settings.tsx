import { useEffect, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Alert, Button, Card, Select, Space, Typography, Upload, message } from 'antd';
import type { UploadProps } from 'antd';
import { DownloadOutlined, InboxOutlined, ImportOutlined } from '@ant-design/icons';
import * as projectsApi from '../api/projects';
import { exportProject, previewImport, runImport, triggerDownload } from '../api/importExport';
import { extractErrorMessage } from '../api/errors';
import type { ImportPreviewDto, ImportResultDto, ProjectDto } from '../api/types';
import { useWorkspaces } from '../context/WorkspaceContext';
import {
  LANGUAGE_NAMES,
  SUPPORTED_LANGUAGES,
  changeAppLanguage,
  getStoredLanguage,
  type AppLanguage,
} from '../i18n';

interface ChosenFile {
  name: string;
  sizeKb: number;
  content: string;
}

/** Eşleme alanlarının gösterim etiketleri (common.* anahtarları). */
const MAPPING_FIELDS = ['title', 'description', 'status', 'priority', 'assignee', 'labels', 'dueDate'] as const;

export default function SettingsPage() {
  const { t, i18n } = useTranslation();
  const { selectedId, selectedWorkspace } = useWorkspaces();
  const canWrite = selectedWorkspace?.myRole === 'Admin' || selectedWorkspace?.myRole === 'Member';

  // ---------- Language ----------
  const currentLang = (getStoredLanguage() ?? i18n.language.split('-')[0]) as AppLanguage;

  // ---------- Projects (export/import target) ----------
  const [projects, setProjects] = useState<ProjectDto[]>([]);
  const [projectsLoading, setProjectsLoading] = useState(false);
  const [exportProjectId, setExportProjectId] = useState<number | null>(null);
  const [importProjectId, setImportProjectId] = useState<number | null>(null);
  const [downloading, setDownloading] = useState<'csv' | 'json' | null>(null);

  useEffect(() => {
    if (selectedId == null) return;
    let cancelled = false;
    setProjectsLoading(true);
    projectsApi
      .listProjects(selectedId)
      .then((list) => {
        if (cancelled) return;
        setProjects(list);
        setExportProjectId((prev) => (prev != null && list.some((p) => p.id === prev) ? prev : list[0]?.id ?? null));
        setImportProjectId((prev) => (prev != null && list.some((p) => p.id === prev) ? prev : list[0]?.id ?? null));
      })
      .catch(() => {
        /* hata zaten global interceptor'da gösterilir */
      })
      .finally(() => {
        if (!cancelled) setProjectsLoading(false);
      });
    return () => {
      cancelled = true;
    };
  }, [selectedId]);

  const handleDownload = async (format: 'csv' | 'json') => {
    if (exportProjectId == null) return;
    setDownloading(format);
    try {
      const { blob, fileName } = await exportProject(exportProjectId, format);
      triggerDownload(blob, fileName);
    } catch (err) {
      message.error(extractErrorMessage(err));
    } finally {
      setDownloading(null);
    }
  };

  // ---------- Import ----------
  const [chosenFile, setChosenFile] = useState<ChosenFile | null>(null);
  const [preview, setPreview] = useState<ImportPreviewDto | null>(null);
  const [result, setResult] = useState<ImportResultDto | null>(null);
  const [importing, setImporting] = useState(false);

  const uploadProps: UploadProps = {
    accept: '.csv,text/csv',
    showUploadList: false,
    beforeUpload: async (file) => {
      setResult(null);
      setPreview(null);
      if (!/\.csv$/i.test(file.name)) {
        message.error(t('settings.invalidFileType'));
        return false;
      }
      try {
        const content = await file.text();
        setChosenFile({ name: file.name, sizeKb: Math.max(1, Math.round(file.size / 1024)), content });
      } catch {
        message.error(t('settings.invalidFileType'));
      }
      return false; // antd'un kendi yüklemesini engelle — içeriği kendimiz okuyoruz
    },
  };

  const handlePreview = async () => {
    if (selectedId == null || importProjectId == null || !chosenFile) return;
    setImporting(true);
    try {
      const data = await previewImport({
        workspaceId: selectedId,
        projectId: importProjectId,
        fileName: chosenFile.name,
        content: chosenFile.content,
      });
      setPreview(data);
      setResult(null);
    } catch (err) {
      message.error(extractErrorMessage(err));
    } finally {
      setImporting(false);
    }
  };

  const handleRunImport = async () => {
    if (selectedId == null || importProjectId == null || !chosenFile) return;
    setImporting(true);
    try {
      const data = await runImport({
        workspaceId: selectedId,
        projectId: importProjectId,
        fileName: chosenFile.name,
        content: chosenFile.content,
      });
      setResult(data);
      setPreview(null);
    } catch (err) {
      message.error(extractErrorMessage(err));
    } finally {
      setImporting(false);
    }
  };

  const projectOptions = projects.map((p) => ({ value: p.id, label: p.name }));

  return (
    <div>
      <Typography.Title level={4} style={{ marginTop: 0 }}>
        {t('settings.title')}
      </Typography.Title>

      {/* ---------- Language ---------- */}
      <Card title={t('settings.languageTitle')} size="small" style={{ marginBottom: 16, maxWidth: 720 }}>
        <Typography.Paragraph type="secondary">{t('settings.languageDesc')}</Typography.Paragraph>
        <Select
          aria-label={t('settings.languageTitle')}
          style={{ width: 240 }}
          value={currentLang}
          onChange={(value: AppLanguage) => changeAppLanguage(value)}
          options={SUPPORTED_LANGUAGES.map((lang) => ({ value: lang, label: LANGUAGE_NAMES[lang] }))}
        />
      </Card>

      {/* ---------- Export ---------- */}
      <Card title={t('settings.exportTitle')} size="small" style={{ marginBottom: 16, maxWidth: 720 }}>
        <Typography.Paragraph type="secondary">{t('settings.exportDesc')}</Typography.Paragraph>
        <Space wrap align="center">
          <Select
            aria-label={t('settings.exportProject')}
            style={{ minWidth: 220 }}
            placeholder={t('board.selectProject')}
            loading={projectsLoading}
            value={exportProjectId ?? undefined}
            onChange={(value: number) => setExportProjectId(value)}
            options={projectOptions}
          />
          <Button
            icon={<DownloadOutlined />}
            disabled={exportProjectId == null}
            loading={downloading === 'csv'}
            onClick={() => void handleDownload('csv')}
          >
            {t('settings.downloadCsv')}
          </Button>
          <Button
            icon={<DownloadOutlined />}
            disabled={exportProjectId == null}
            loading={downloading === 'json'}
            onClick={() => void handleDownload('json')}
          >
            {t('settings.downloadJson')}
          </Button>
        </Space>
      </Card>

      {/* ---------- Import ---------- */}
      <Card title={t('settings.importTitle')} size="small" style={{ maxWidth: 720 }}>
        <Typography.Paragraph type="secondary">{t('settings.importDesc')}</Typography.Paragraph>

        <Upload.Dragger {...uploadProps} style={{ textAlign: 'center', marginBottom: 16 }}>
          <p className="ant-upload-drag-icon">
            <InboxOutlined />
          </p>
          <p className="ant-upload-text">{t('settings.chooseFile')}</p>
        </Upload.Dragger>

        {chosenFile ? (
          <Typography.Paragraph data-testid="import-chosen-file" style={{ marginTop: 0 }}>
            {t('settings.selectedFile', { name: chosenFile.name, size: chosenFile.sizeKb })}
          </Typography.Paragraph>
        ) : (
          <Typography.Paragraph type="secondary">{t('settings.noFileChosen')}</Typography.Paragraph>
        )}

        <Space wrap align="center" style={{ marginBottom: 16 }}>
          <Select
            aria-label={t('settings.targetProject')}
            style={{ minWidth: 220 }}
            placeholder={t('settings.targetProject')}
            loading={projectsLoading}
            disabled={!canWrite}
            value={importProjectId ?? undefined}
            onChange={(value: number) => setImportProjectId(value)}
            options={projectOptions}
          />
          <Button
            icon={<InboxOutlined />}
            disabled={chosenFile == null || importProjectId == null}
            loading={importing && preview == null}
            onClick={() => void handlePreview()}
          >
            {t('settings.previewBtn')}
          </Button>
          <Button
            type="primary"
            icon={<ImportOutlined />}
            disabled={preview == null || importProjectId == null || !canWrite}
            loading={importing && preview != null}
            onClick={() => void handleRunImport()}
          >
            {t('settings.importBtn')}
          </Button>
        </Space>

        {result && (
          <Alert
            data-testid="import-result"
            type={result.errors.length > 0 ? 'warning' : 'success'}
            showIcon
            style={{ marginBottom: 16 }}
            message={t('settings.resultSummary', {
              created: result.created,
              skipped: result.skipped,
              unmatched: result.unmatchedAssignees,
              tags: result.tagsCreated,
            })}
            description={result.errors.length > 0 ? <ul style={{ margin: 0, paddingLeft: 18 }}>{result.errors.map((e) => <li key={e}>{e}</li>)}</ul> : undefined}
          />
        )}

        {preview && (
          <div data-testid="import-preview">
            <Typography.Paragraph style={{ marginBottom: 4 }}>
              <strong>{t('settings.detectedSource', { source: preview.source })}</strong>
            </Typography.Paragraph>
            <Typography.Paragraph type="secondary">{t('settings.rowsFound', { count: preview.rowCount })}</Typography.Paragraph>

            {preview.warnings.length > 0 && (
              <Alert
                type="warning"
                showIcon
                style={{ marginBottom: 12 }}
                message={t('settings.warningsTitle')}
                description={<ul style={{ margin: 0, paddingLeft: 18 }}>{preview.warnings.map((w) => <li key={w}>{w}</li>)}</ul>}
              />
            )}

            <Typography.Text strong>{t('settings.mappingTitle')}</Typography.Text>
            <div style={{ margin: '8px 0 16px' }}>
              {MAPPING_FIELDS.filter((field) => preview.mapping[field]).map((field) => (
                <Typography.Paragraph key={field} style={{ marginBottom: 4, fontSize: 13 }}>
                  <strong>{t(`common.${field === 'labels' ? 'tags' : field}`)}</strong> →{' '}
                  <code>{preview.mapping[field] as string}</code>
                </Typography.Paragraph>
              ))}
            </div>

            {preview.sampleRows.length > 0 && (
              <>
                <Typography.Text strong>{t('settings.sampleTitle')}</Typography.Text>
                <div style={{ overflowX: 'auto', marginTop: 8 }}>
                    <table style={{ borderCollapse: 'collapse', fontSize: 12, width: '100%' }}>
                      <thead>
                        <tr>
                          {Object.keys(preview.sampleRows[0]).map((col) => (
                            <th key={col} style={{ border: '1px solid rgba(128,128,128,0.3)', padding: '4px 8px', textAlign: 'left' }}>
                              {col}
                            </th>
                          ))}
                        </tr>
                      </thead>
                      <tbody>
                        {preview.sampleRows.map((row, i) => (
                          <tr key={i}>
                            {Object.values(row).map((cell, j) => (
                              <td key={j} style={{ border: '1px solid rgba(128,128,128,0.3)', padding: '4px 8px' }}>
                                {cell}
                              </td>
                            ))}
                          </tr>
                        ))}
                      </tbody>
                    </table>
                  </div>
                </>
              )}
          </div>
        )}
      </Card>
    </div>
  );
}