import { useState } from 'react';
import type { ReactNode } from 'react';
import { Outlet, useLocation, useNavigate } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import {
  Avatar,
  Button,
  Dropdown,
  Empty,
  Form,
  Input,
  Layout,
  Menu,
  Modal,
  Select,
  Space,
  Spin,
  message,
} from 'antd';
import {
  ApiOutlined,
  CalendarOutlined,
  DashboardOutlined,
  HistoryOutlined,
  LogoutOutlined,
  MoonOutlined,
  PictureOutlined,
  PlusOutlined,
  ProjectOutlined,
  SettingOutlined,
  SunOutlined,
  TableOutlined,
  TeamOutlined,
  UserOutlined,
} from '@ant-design/icons';
import ProfilePictureModal from './ProfilePictureModal';
import { useAuth } from '../context/AuthContext';
import { useTheme } from '../context/ThemeContext';
import { useWorkspaces } from '../context/WorkspaceContext';
import { extractErrorMessage } from '../api/errors';
import { initials } from '../utils/labels';

const { Sider, Header, Content } = Layout;

/** Kenar çubuğu menü tanımları (etiketler i18n anahtarıyla component içinde çözülür). */
const MENU_ITEMS: { key: string; icon: ReactNode; labelKey: string }[] = [
  { key: '/dashboard', icon: <DashboardOutlined />, labelKey: 'nav.dashboard' },
  { key: '/projects', icon: <ProjectOutlined />, labelKey: 'nav.projects' },
  { key: '/board', icon: <TableOutlined />, labelKey: 'nav.board' },
  { key: '/calendar', icon: <CalendarOutlined />, labelKey: 'nav.calendar' },
  { key: '/activity', icon: <HistoryOutlined />, labelKey: 'nav.activity' },
  { key: '/members', icon: <TeamOutlined />, labelKey: 'nav.members' },
  { key: '/api-mcp', icon: <ApiOutlined />, labelKey: 'nav.apiMcp' },
  { key: '/settings', icon: <SettingOutlined />, labelKey: 'nav.settings' },
];

export default function AppLayout() {
  const navigate = useNavigate();
  const location = useLocation();
  const { t } = useTranslation();
  const { user, logout, updateUser } = useAuth();
  const { theme, toggleTheme } = useTheme();
  const { workspaces, selectedId, selectWorkspace, loading, error, refresh, createWorkspace } = useWorkspaces();

  const [collapsed, setCollapsed] = useState(false);
  const [createOpen, setCreateOpen] = useState(false);
  const [creating, setCreating] = useState(false);
  const [profileOpen, setProfileOpen] = useState(false);
  const [form] = Form.useForm<{ name: string; description?: string }>();

  const selectedKey =
    MENU_ITEMS.find((item) => location.pathname.startsWith(item.key))?.key ?? '/dashboard';

  const handleCreateWorkspace = async () => {
    try {
      const values = await form.validateFields();
      setCreating(true);
      await createWorkspace(values.name.trim(), values.description?.trim() || undefined);
      message.success(t('layout.workspaceCreated'));
      setCreateOpen(false);
      form.resetFields();
    } catch (err) {
      if (err instanceof Error && err.message) message.error(extractErrorMessage(err));
    } finally {
      setCreating(false);
    }
  };

  const userMenuItems = [
    {
      key: 'picture',
      icon: <PictureOutlined />,
      label: user?.avatar ? t('layout.changePicture') : t('layout.addPicture'),
      onClick: () => setProfileOpen(true),
    },
    { type: 'divider' as const },
    {
      key: 'logout',
      icon: <LogoutOutlined />,
      label: t('layout.logout'),
      onClick: () => {
        logout();
        navigate('/login');
      },
    },
  ];

  let body: ReactNode;
  if (loading) {
    body = (
      <div style={{ display: 'flex', justifyContent: 'center', padding: 80 }}>
        <Spin size="large" tip={t('layout.loadingWorkspaces')} />
      </div>
    );
  } else if (error && workspaces.length === 0) {
    body = (
      <Empty description={error}>
        <Button onClick={() => void refresh()}>{t('common.retry')}</Button>
      </Empty>
    );
  } else if (workspaces.length === 0) {
    body = (
      <div style={{ display: 'flex', justifyContent: 'center', padding: 80 }}>
        <Empty description={t('layout.noWorkspaces')}>
          <Button type="primary" icon={<PlusOutlined />} onClick={() => setCreateOpen(true)}>
            {t('layout.createWorkspace')}
          </Button>
        </Empty>
      </div>
    );
  } else {
    body = <Outlet />;
  }

  return (
    <Layout style={{ minHeight: '100vh' }}>
      <Sider
        collapsible
        collapsed={collapsed}
        onCollapse={setCollapsed}
        breakpoint="lg"
        width={220}
        theme={theme === 'dark' ? 'dark' : 'light'}
      >
        <div
          style={{
            height: 48,
            margin: 8,
            display: 'flex',
            alignItems: 'center',
            justifyContent: 'center',
            gap: 8,
            color: '#1677ff',
            fontWeight: 700,
            fontSize: collapsed ? 14 : 18,
            whiteSpace: 'nowrap',
            overflow: 'hidden',
          }}
        >
          <ProjectOutlined /> {!collapsed && 'TaskForge'}
        </div>
        <Menu
          theme={theme === 'dark' ? 'dark' : 'light'}
          mode="inline"
          selectedKeys={[selectedKey]}
          items={MENU_ITEMS.map((item) => ({ key: item.key, icon: item.icon, label: t(item.labelKey) }))}
          onClick={({ key }) => navigate(key)}
        />
      </Sider>

      <Layout>
        <Header
          style={{
            display: 'flex',
            alignItems: 'center',
            justifyContent: 'space-between',
            gap: 12,
            paddingInline: 16,
            background: theme === 'dark' ? '#141414' : '#ffffff',
            borderBottom: '1px solid rgba(128,128,128,0.2)',
          }}
        >
          <Space size="middle">
            <Select
              aria-label="Workspace"
              style={{ minWidth: 180 }}
              placeholder={t('layout.selectWorkspace')}
              value={selectedId}
              onChange={(value: number) => selectWorkspace(value)}
              options={workspaces.map((w) => ({ value: w.id, label: w.name }))}
            />
            <Button
              type="text"
              icon={<PlusOutlined />}
              aria-label={t('layout.createWorkspace')}
              title={t('layout.createWorkspace')}
              onClick={() => {
                form.resetFields();
                setCreateOpen(true);
              }}
            />
          </Space>

          <Space size="middle">
            <Button
              type="text"
              icon={theme === 'dark' ? <SunOutlined /> : <MoonOutlined />}
              onClick={toggleTheme}
              aria-label={t('layout.toggleTheme')}
            />
            <Dropdown menu={{ items: userMenuItems }} trigger={['click']}>
              <Space style={{ cursor: 'pointer' }}>
                <Avatar src={user?.avatar ?? undefined} style={{ backgroundColor: '#1677ff' }} icon={<UserOutlined />}>
                  {user ? initials(user.displayName) : '?'}
                </Avatar>
                {!collapsed && <span>{user?.displayName}</span>}
              </Space>
            </Dropdown>
          </Space>
        </Header>

        <Content style={{ padding: 24, background: theme === 'dark' ? '#000' : '#f5f5f5', minHeight: 280 }}>
          {body}
        </Content>
      </Layout>

      <Modal
        title={t('layout.createWorkspace')}
        open={createOpen}
        onOk={() => void handleCreateWorkspace()}
        confirmLoading={creating}
        onCancel={() => {
          setCreateOpen(false);
          form.resetFields();
        }}
        okText={t('common.create')}
      >
        <Form form={form} layout="vertical" initialValues={{ name: 'my first project' }}>
          <Form.Item
            name="name"
            label={t('common.name')}
            rules={[{ required: true, message: t('layout.workspaceNameRequired') }]}
          >
            <Input placeholder={t('layout.workspaceNamePlaceholder')} maxLength={100} />
          </Form.Item>
          <Form.Item name="description" label={t('common.description')}>
            <Input.TextArea rows={3} maxLength={500} placeholder={t('common.optional')} />
          </Form.Item>
        </Form>
      </Modal>

      <ProfilePictureModal
        open={profileOpen}
        currentAvatar={user?.avatar ?? null}
        onClose={() => setProfileOpen(false)}
        onSaved={(updated) => updateUser(updated)}
      />
    </Layout>
  );
}