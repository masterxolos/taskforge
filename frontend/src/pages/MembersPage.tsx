import { useEffect, useState } from 'react';
import { useTranslation } from 'react-i18next';
import {
  Alert,
  Avatar,
  Button,
  Form,
  Input,
  Modal,
  Popconfirm,
  Select,
  Space,
  Spin,
  Table,
  Tag,
  Typography,
  message,
} from 'antd';
import type { TableProps } from 'antd';
import { DeleteOutlined, LockOutlined, PlusOutlined } from '@ant-design/icons';
import * as workspacesApi from '../api/workspaces';
import { extractErrorMessage } from '../api/errors';
import type { WorkspaceMemberDto, WorkspaceRole } from '../api/types';
import { useWorkspaces } from '../context/WorkspaceContext';
import { ROLE_COLORS, initials } from '../utils/labels';

const ROLES: WorkspaceRole[] = ['Admin', 'Member', 'Viewer'];

interface AddMemberFormValues {
  email: string;
  role: WorkspaceRole;
}

export default function MembersPage() {
  const { t } = useTranslation();
  const { selectedId, selectedWorkspace } = useWorkspaces();
  const [members, setMembers] = useState<WorkspaceMemberDto[]>([]);
  const [loading, setLoading] = useState(false);

  const [addOpen, setAddOpen] = useState(false);
  const [adding, setAdding] = useState(false);
  // Inline error inside the modal — a transient toast is easy to miss.
  const [addError, setAddError] = useState<string | null>(null);
  const [form] = Form.useForm<AddMemberFormValues>();

  const isAdmin = selectedWorkspace?.myRole === 'Admin';
  const ownerId = selectedWorkspace?.ownerId ?? null;

  const load = async () => {
    if (selectedId == null) return;
    setLoading(true);
    try {
      setMembers(await workspacesApi.listMembers(selectedId));
    } catch (err) {
      message.error(extractErrorMessage(err));
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => {
    void load();
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [selectedId]);

  const handleAdd = async () => {
    if (selectedId == null) return;
    setAddError(null);
    try {
      const values = await form.validateFields();
      setAdding(true);
      await workspacesApi.addMember(selectedId, { email: values.email.trim(), role: values.role });
      message.success(t('members.added'));
      setAddOpen(false);
      form.resetFields();
      await load();
    } catch (err) {
      // Validation errors are shown by the Form itself; API errors go inline in the modal.
      if (!(err && typeof err === 'object' && 'errorFields' in err)) {
        setAddError(extractErrorMessage(err));
      }
    } finally {
      setAdding(false);
    }
  };

  const handleRoleChange = async (member: WorkspaceMemberDto, role: WorkspaceRole) => {
    if (selectedId == null) return;
    if (member.userId === ownerId) {
      message.warning(t('members.ownerWarning'));
      return;
    }
    try {
      await workspacesApi.updateMemberRole(selectedId, member.userId, role);
      message.success(t('members.roleUpdated'));
      await load();
    } catch (err) {
      message.error(extractErrorMessage(err));
    }
  };

  const handleRemove = async (member: WorkspaceMemberDto) => {
    if (selectedId == null) return;
    try {
      await workspacesApi.removeMember(selectedId, member.userId);
      message.success(t('members.removed'));
      await load();
    } catch (err) {
      message.error(extractErrorMessage(err));
    }
  };

  const columns: TableProps<WorkspaceMemberDto>['columns'] = [
    {
      title: t('members.title'),
      key: 'member',
      render: (_, member) => (
        <Space>
          <Avatar style={{ backgroundColor: '#1677ff' }}>{initials(member.displayName)}</Avatar>
          <span>
            <div style={{ fontWeight: 600 }}>
              {member.displayName}
              {member.userId === ownerId && (
                <Tag color="gold" style={{ marginLeft: 8 }}>
                  {t('members.owner')}
                </Tag>
              )}
            </div>
            <Typography.Text type="secondary" style={{ fontSize: 12 }}>
              {member.email}
            </Typography.Text>
          </span>
        </Space>
      ),
    },
    {
      title: t('common.role'),
      key: 'role',
      render: (_, member) =>
        isAdmin && member.userId !== ownerId ? (
          <Select
            size="small"
            style={{ width: 120 }}
            value={member.role}
            onChange={(value: WorkspaceRole) => void handleRoleChange(member, value)}
            options={ROLES.map((role) => ({ value: role, label: t(`role.${role}`) }))}
          />
        ) : (
          <Tag color={ROLE_COLORS[member.role] ?? 'default'}>
            {member.userId === ownerId ? <LockOutlined /> : null} {t(`role.${member.role}`)}
          </Tag>
        ),
    },
    {
      title: t('members.joined'),
      key: 'joinedAt',
      render: (_, member) => new Date(member.joinedAt).toLocaleDateString(),
    },
  ];

  if (isAdmin) {
    columns.push({
      title: '',
      key: 'actions',
      render: (_, member) =>
        member.userId !== ownerId ? (
          <Popconfirm
            title={t('members.removeConfirm', { name: member.displayName })}
            okText={t('common.delete')}
            okButtonProps={{ danger: true }}
            onConfirm={() => void handleRemove(member)}
          >
            <Button type="text" danger size="small" icon={<DeleteOutlined />} />
          </Popconfirm>
        ) : null,
    });
  }

  return (
    <div>
      <Space style={{ width: '100%', justifyContent: 'space-between', marginBottom: 16 }}>
        <Typography.Title level={4} style={{ margin: 0 }}>
          {t('members.title')} {members.length > 0 && `(${members.length})`}
        </Typography.Title>
        {isAdmin && (
          <Button
            type="primary"
            icon={<PlusOutlined />}
            onClick={() => {
              setAddError(null);
              setAddOpen(true);
            }}
          >
            {t('members.addMember')}
          </Button>
        )}
      </Space>

      {!isAdmin && (
        <Typography.Paragraph type="secondary">{t('members.readOnlyNote')}</Typography.Paragraph>
      )}

      <Spin spinning={loading}>
        <Table<WorkspaceMemberDto>
          rowKey="userId"
          columns={columns}
          dataSource={members}
          pagination={false}
          locale={{ emptyText: t('members.empty') }}
        />
      </Spin>

      <Modal
        title={t('members.addMember')}
        open={addOpen}
        onOk={() => void handleAdd()}
        confirmLoading={adding}
        onCancel={() => {
          setAddOpen(false);
          form.resetFields();
        }}
        okText={t('common.add')}
      >
        <Typography.Paragraph type="secondary" style={{ marginTop: 0 }}>
          {t('members.modalNote')}
        </Typography.Paragraph>
        {addError && (
          <Alert
            type="error"
            showIcon
            closable
            message={addError}
            style={{ marginBottom: 12 }}
            onClose={() => setAddError(null)}
          />
        )}
        <Form form={form} layout="vertical" initialValues={{ role: 'Member' }}>
          <Form.Item
            name="email"
            label={t('common.email')}
            rules={[
              { required: true, message: t('auth.emailRequired') },
              { type: 'email', message: t('auth.emailInvalid') },
            ]}
          >
            <Input placeholder={t('members.emailPlaceholder')} />
          </Form.Item>
          <Form.Item name="role" label={t('common.role')}>
            <Select options={ROLES.map((role) => ({ value: role, label: t(`role.${role}`) }))} />
          </Form.Item>
        </Form>
      </Modal>
    </div>
  );
}