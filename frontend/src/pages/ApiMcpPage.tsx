import { useMemo, useState } from 'react';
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

/** MCP sunucusunun sunduğu araçlar (backend McpEndpoint ile birebir aynı). */
const TOOLS: { name: string; desc: string }[] = [
  { name: 'list_workspaces', desc: "Kullanıcının üye olduğu workspace'leri listeler." },
  { name: 'list_projects', desc: 'Workspace projelerini görev sayılarıyla listeler.' },
  { name: 'list_tasks', desc: 'Görevleri durum/arama filtresiyle listeler (max 50).' },
  { name: 'get_task', desc: 'Görev detayını etiketler, alt görevler, bağımlılıklar ve yorumlarla döner.' },
  { name: 'create_task', desc: 'Projeye yeni görev ekler (Todo kolonunun sonuna).' },
  { name: 'move_task', desc: 'Görevi kanban kolonuna/ikonumuna taşır.' },
  { name: 'add_comment', desc: 'Göreve yorum ekler.' },
  { name: 'dashboard_stats', desc: 'Workspace istatistiklerini döner (durum/priorite, gecikmiş/yaklaşan).' },
];

export default function ApiMcpPage() {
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
      message.success(`${label} panoya kopyalandı`);
    } catch {
      message.error('Kopyalama başarısız oldu');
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
      if (!response.ok) throw new Error(`Sunucu HTTP ${response.status} döndü`);
      const data = (await response.json()) as { result?: { tools?: unknown[] } };
      setTestResult({ ok: true, text: `Bağlantı başarılı — sunucu ${data.result?.tools?.length ?? 0} araç bildirdi.` });
    } catch (err) {
      setTestResult({ ok: false, text: err instanceof Error ? err.message : 'Bağlantı kurulamadı' });
    } finally {
      setTesting(false);
    }
  };

  return (
    <div style={{ maxWidth: 1100 }}>
      <Title level={3}>
        <ApiOutlined /> API &amp; MCP
      </Title>
      <Paragraph type="secondary">
        TaskForge hem REST API hem de MCP (Model Context Protocol) sunucusu sağlar. Aşağıdaki bağlantılar ve
        yapılandırmalar Claude ile OpenAI Codex entegrasyonu için hazırdır.
      </Paragraph>

      {!token && (
        <Alert
          type="warning"
          showIcon
          style={{ marginBottom: 16 }}
          message="Aktif oturum token'ı bulunamadı."
          description="Yapılandırmaya gömülecek token için yeniden giriş yapın."
        />
      )}

      <Row gutter={[16, 16]}>
        {/* ---------- REST API ---------- */}
        <Col xs={24} lg={10}>
          <Card title="REST API (OpenAPI)" extra={<BookOutlined />} style={{ height: '100%' }}>
            <Space direction="vertical" size="middle" style={{ width: '100%' }}>
              <div>
                <Text type="secondary">Base URL</Text>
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
                  Swagger UI'ı aç
                </Button>
                <Button icon={<CopyOutlined />} onClick={() => void copy(openApiUrl, 'OpenAPI JSON URL')}>
                  OpenAPI JSON'u kopyala
                </Button>
              </Space>

              <Paragraph type="secondary" style={{ marginBottom: 0 }}>
                Tüm uçlar JWT korumalıdır (<Text code>Authorization: Bearer &lt;token&gt;</Text>). Etkileşimli
                deneme için Swagger UI'ı kullanın; makine okunur şema:{' '}
                <Link href={openApiUrl} target="_blank">
                  /openapi/v1.json
                </Link>
              </Paragraph>
            </Space>
          </Card>
        </Col>

        {/* ---------- MCP Server ---------- */}
        <Col xs={24} lg={14}>
          <Card title="MCP Sunucusu" extra={<ThunderboltOutlined />} style={{ height: '100%' }}>
            <Space direction="vertical" size="middle" style={{ width: '100%' }}>
              <div>
                <Text type="secondary">Endpoint (Streamable HTTP, JSON-RPC 2.0)</Text>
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
                  Bağlantıyı test et
                </Button>
                <Button icon={<CopyOutlined />} onClick={() => void copy(mcpUrl, 'MCP URL')}>
                  MCP URL'yi kopyala
                </Button>
              </Space>

              {testResult && (
                <Alert type={testResult.ok ? 'success' : 'error'} showIcon message={testResult.text} />
              )}

              <div>
                <Text strong>Claude'a ekleme</Text>
                <ol style={{ margin: '8px 0', paddingLeft: 20 }}>
                  <li>
                    <Button
                      type="link"
                      size="small"
                      style={{ padding: 0 }}
                      onClick={() => window.open('https://claude.ai', '_blank')}
                    >
                      Claude'u aç
                    </Button>{' '}
                    → Settings → Connectors → <Text strong>Add custom connector</Text>
                  </li>
                  <li>
                    URL olarak <Text code copyable={{ text: mcpUrl }}>{mcpUrl}</Text> yapıştırın.
                  </li>
                  <li>
                    Auth yöntemi olarak <Text strong>Custom header</Text> seçin:{' '}
                    <Text code>Authorization</Text> ={' '}
                    <Text code copyable={{ text: token ? `Bearer ${token}` : '' }}>
                      Bearer {token ? `${token.slice(0, 12)}…` : '<token>'}
                    </Text>{' '}
                    (tam değer için kopyala butonunu kullanın).
                  </li>
                </ol>
              </div>

              <div>
                <Space style={{ marginBottom: 4 }}>
                  <Text strong>Claude Desktop / diğer istemciler</Text>
                  <Button size="small" icon={<CopyOutlined />} onClick={() => void copy(desktopConfig, 'MCP config')}>
                    Config'i kopyala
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
                  <Text strong>Codex (OpenAI) — ~/.codex/config.toml</Text>
                  <Button size="small" icon={<CopyOutlined />} onClick={() => void copy(codexConfig, 'Codex config')}>
                    Config'i kopyala
                  </Button>
                </Space>
                <ol style={{ margin: '8px 0', paddingLeft: 20 }}>
                  <li>
                    <Text code>~/.codex/config.toml</Text> dosyasını açın (yoksa oluşturun).
                  </li>
                  <li>Aşağıdaki snippet'i ekleyin ve Codex'i yeniden başlatın.</li>
                  <li>
                    Doğrulama: terminalde <Text code>codex mcp list</Text> → taskforge görünmeli.
                  </li>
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
                  Alternatif: token'ı config'e gömmek yerine ortam değişkeninden okumak isterseniz{' '}
                  <Text code>[mcp_servers.taskforge]</Text> altına <Text code>bearer_token_env_var = "TASKFORGE_TOKEN"</Text>{' '}
                  ekleyip token'ı ortam değişkeni olarak verin.
                </Paragraph>
              </div>

              <Alert
                type="info"
                showIcon
                message="Token notu"
                description="Yapılandırmaya gömülen değer mevcut giriş JWT'inizdir; süresi dolduğunda yeniden giriş yapıp config'i güncelleyin."
              />
            </Space>
          </Card>
        </Col>

        {/* ---------- Araçlar ---------- */}
        <Col span={24}>
          <Card title="MCP Araçları (8)" size="small">
            <Row gutter={[12, 12]}>
              {TOOLS.map((tool) => (
                <Col xs={24} md={12} xl={8} key={tool.name}>
                  <Space align="start">
                    <Tag color="blue" style={{ marginTop: 2 }}>
                      {tool.name}
                    </Tag>
                    <Text type="secondary" style={{ fontSize: 13 }}>
                      {tool.desc}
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