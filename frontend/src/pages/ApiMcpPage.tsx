import { useMemo, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Alert, Button, Card, Col, Row, Space, Tag, Typography, message } from 'antd';
import {
  ApiOutlined,
  BookOutlined,
  CopyOutlined,
  LinkOutlined,
  ThunderboltOutlined,
} from '@ant-design/icons';
import { getToken } from '../api/client';

const { Title, Paragraph, Text, Link } = Typography;

/** MCP sunucusunun sunduğu araçlar (backend McpEndpoint ile birebir aynı); açıklamalar i18n'de. */
const TOOLS: { name: string; descKey: string }[] = [
  { name: 'list_workspaces', descKey: 'apiMcp.toolListWorkspaces' },
  { name: 'list_projects', descKey: 'apiMcp.toolListProjects' },
  { name: 'list_tasks', descKey: 'apiMcp.toolListTasks' },
  { name: 'get_task', descKey: 'apiMcp.toolGetTask' },
  { name: 'create_task', descKey: 'apiMcp.toolCreateTask' },
  { name: 'move_task', descKey: 'apiMcp.toolMoveTask' },
  { name: 'add_comment', descKey: 'apiMcp.toolAddComment' },
  { name: 'dashboard_stats', descKey: 'apiMcp.toolDashboardStats' },
];

export default function ApiMcpPage() {
  const { t } = useTranslation();
  const token = getToken();
  const backendOrigin = `${window.location.protocol}//${window.location.hostname}:5080`;
  const mcpUrl = `${backendOrigin}/mcp`;
  const docsUrl = `${backendOrigin}/docs`;
  const openApiUrl = `${backendOrigin}/openapi/v1.json`;

  const [testing, setTesting] = useState(false);
  const [testResult, setTestResult] = useState<{ ok: boolean; text: string } | null>(null);

  const desktopConfig = useMemo(
    () =>
      JSON.stringify(
        {
          mcpServers: {
            taskforge: {
              url: mcpUrl,
              ...(token ? { headers: { Authorization: `Bearer ${token}` } } : {}),
            },
          },
        },
        null,
        2,
      ),
    [mcpUrl, token],
  );

  // OpenAI Codex okur: ~/.codex/config.toml → [mcp_servers.<id>] (Streamable HTTP + http_headers).
  const codexConfig = useMemo(
    () =>
      [
        '[mcp_servers.taskforge]',
        `url = "${mcpUrl}"`,
        '',
        '[mcp_servers.taskforge.http_headers]',
        `Authorization = "Bearer ${token ?? '<TOKEN>'}"`,
      ].join('\n'),
    [mcpUrl, token],
  );

  const copy = async (text: string, label: string) => {
    try {
      await navigator.clipboard.writeText(text);
      message.success(t('apiMcp.copiedToClipboard', { label }));
    } catch {
      message.error(t('apiMcp.copyFailed'));
    }
  };

  const testConnection = async () => {
    setTesting(true);
    setTestResult(null);
    try {
      const response = await fetch(mcpUrl, {
        method: 'POST',
        headers: {
          'Content-Type': 'application/json',
          ...(token ? { Authorization: `Bearer ${token}` } : {}),
        },
        body: JSON.stringify({ jsonrpc: '2.0', id: 1, method: 'tools/list' }),
      });
      if (!response.ok) throw new Error(t('apiMcp.serverReturned', { status: response.status }));
      const data = (await response.json()) as { result?: { tools?: unknown[] } };
      setTestResult({ ok: true, text: t('apiMcp.connectionOk', { count: data.result?.tools?.length ?? 0 }) });
    } catch (err) {
      setTestResult({ ok: false, text: err instanceof Error ? err.message : t('apiMcp.connectionFailed') });
    } finally {
      setTesting(false);
    }
  };

  return (
    <div style={{ maxWidth: 1100 }}>
      <Title level={3}>
        <ApiOutlined /> {t('apiMcp.title')}
      </Title>
      <Paragraph type="secondary">{t('apiMcp.intro')}</Paragraph>

      {!token && (
        <Alert
          type="warning"
          showIcon
          style={{ marginBottom: 16 }}
          message={t('apiMcp.noTokenTitle')}
          description={t('apiMcp.noTokenDesc')}
        />
      )}

      <Row gutter={[16, 16]}>
        {/* ---------- REST API ---------- */}
        <Col xs={24} lg={10}>
          <Card title={t('apiMcp.restCardTitle')} extra={<BookOutlined />} style={{ height: '100%' }}>
            <Space direction="vertical" size="middle" style={{ width: '100%' }}>
              <div>
                <Text type="secondary">{t('apiMcp.baseUrl')}</Text>
                <pre
                  style={{
                    margin: '4px 0 0',
                    padding: 8,
                    background: 'rgba(128,128,128,0.12)',
                    borderRadius: 6,
                  }}
                >
                  {backendOrigin}/api
                </pre>
              </div>

              <Space wrap>
                <Button type="primary" icon={<LinkOutlined />} onClick={() => window.open(docsUrl, '_blank')}>
                  {t('apiMcp.openSwagger')}
                </Button>
                <Button icon={<CopyOutlined />} onClick={() => void copy(openApiUrl, 'OpenAPI JSON URL')}>
                  {t('apiMcp.copyOpenApi')}
                </Button>
              </Space>

              <Paragraph type="secondary" style={{ marginBottom: 0 }}>
                {t('apiMcp.jwtNote')}{' '}
                <Link href={openApiUrl} target="_blank">
                  /openapi/v1.json
                </Link>
              </Paragraph>
            </Space>
          </Card>
        </Col>

        {/* ---------- MCP Server ---------- */}
        <Col xs={24} lg={14}>
          <Card title={t('apiMcp.mcpCardTitle')} extra={<ThunderboltOutlined />} style={{ height: '100%' }}>
            <Space direction="vertical" size="middle" style={{ width: '100%' }}>
              <div>
                <Text type="secondary">{t('apiMcp.endpointLabel')}</Text>
                <pre
                  style={{
                    margin: '4px 0 0',
                    padding: 8,
                    background: 'rgba(128,128,128,0.12)',
                    borderRadius: 6,
                  }}
                >
                  {mcpUrl}
                </pre>
              </div>

              <Space wrap>
                <Button loading={testing} onClick={() => void testConnection()}>
                  {t('apiMcp.testConnection')}
                </Button>
                <Button icon={<CopyOutlined />} onClick={() => void copy(mcpUrl, 'MCP URL')}>
                  {t('apiMcp.copyMcpUrl')}
                </Button>
              </Space>

              {testResult && (
                <Alert type={testResult.ok ? 'success' : 'error'} showIcon message={testResult.text} />
              )}

              <div>
                <Text strong>{t('apiMcp.addToClaude')}</Text>
                <ol style={{ margin: '8px 0', paddingLeft: 20 }}>
                  <li>
                    <Button
                      type="link"
                      size="small"
                      style={{ padding: 0 }}
                      onClick={() => window.open('https://claude.ai', '_blank')}
                    >
                      {t('apiMcp.openClaude')}
                    </Button>{' '}
                    {t('apiMcp.claudeStep1Suffix')}
                  </li>
                  <li>
                    <Text code copyable={{ text: mcpUrl }}>{mcpUrl}</Text> — {t('apiMcp.pasteAsUrl')}
                  </li>
                  <li>
                    {t('apiMcp.chooseCustomHeader')}{' '}
                    <Text code>Authorization</Text> ={' '}
                    <Text code copyable={{ text: token ? `Bearer ${token}` : '' }}>
                      Bearer {token ? `${token.slice(0, 12)}…` : '<token>'}
                    </Text>{' '}
                    {t('apiMcp.useCopyButton')}
                  </li>
                </ol>
              </div>

              <div>
                <Space style={{ marginBottom: 4 }}>
                  <Text strong>{t('apiMcp.desktopClients')}</Text>
                  <Button size="small" icon={<CopyOutlined />} onClick={() => void copy(desktopConfig, 'MCP config')}>
                    {t('apiMcp.copyConfig')}
                  </Button>
                </Space>
                <pre
                  style={{
                    margin: 0,
                    padding: 8,
                    maxHeight: 220,
                    overflow: 'auto',
                    background: 'rgba(128,128,128,0.12)',
                    borderRadius: 6,
                    fontSize: 12,
                  }}
                >
                  {desktopConfig}
                </pre>
              </div>

              <div>
                <Space style={{ marginBottom: 4 }}>
                  <Text strong>{t('apiMcp.codexTitle')}</Text>
                  <Button size="small" icon={<CopyOutlined />} onClick={() => void copy(codexConfig, 'Codex config')}>
                    {t('apiMcp.copyConfig')}
                  </Button>
                </Space>
                <ol style={{ margin: '8px 0', paddingLeft: 20 }}>
                  <li>{t('apiMcp.codexStep1')}</li>
                  <li>{t('apiMcp.codexStep2')}</li>
                  <li>{t('apiMcp.codexStep3')}</li>
                </ol>
                <pre
                  style={{
                    margin: 0,
                    padding: 8,
                    maxHeight: 220,
                    overflow: 'auto',
                    background: 'rgba(128,128,128,0.12)',
                    borderRadius: 6,
                    fontSize: 12,
                  }}
                >
                  {codexConfig}
                </pre>
                <Paragraph type="secondary" style={{ margin: '8px 0 0', fontSize: 12 }}>
                  {t('apiMcp.codexAlt')}
                </Paragraph>
              </div>

              <Alert
                type="info"
                showIcon
                message={t('apiMcp.tokenNoteTitle')}
                description={t('apiMcp.tokenNoteDesc')}
              />
            </Space>
          </Card>
        </Col>

        {/* ---------- Araçlar ---------- */}
        <Col span={24}>
          <Card title={t('apiMcp.toolsTitle')} size="small">
            <Row gutter={[12, 12]}>
              {TOOLS.map((tool) => (
                <Col xs={24} md={12} xl={8} key={tool.name}>
                  <Space align="start">
                    <Tag color="blue" style={{ marginTop: 2 }}>
                      {tool.name}
                    </Tag>
                    <Text type="secondary" style={{ fontSize: 13 }}>
                      {t(tool.descKey)}
                    </Text>
                  </Space>
                </Col>
              ))}
            </Row>
          </Card>
        </Col>
      </Row>
    </div>
  );
}