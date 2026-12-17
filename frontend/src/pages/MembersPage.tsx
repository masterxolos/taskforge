import { useEffect, useState } from 'react';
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
      message.success('Member added');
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
      message.warning("The workspace owner's role cannot be changed.");
      return;
    }
    try {
      await workspacesApi.updateMemberRole(selectedId, member.userId, role);
      message.success('Role updated');
      await load();
    } catch (err) {
      message.error(extractErrorMessage(err));
    }
  };

  const handleRemove = async (member: WorkspaceMemberDto) => {
    if (selectedId == null) return;
    try {
      await workspacesApi.removeMember(selectedId, member.userId);
      message.success('Member removed');
      await load();
    } catch (err) {
      message.error(extractErrorMessage(err));
    }
  };

  const columns: TableProps<WorkspaceMemberDto>['columns'] = [
    {
      title: 'Member',
      key: 'member',
      render: (_, member) => (
        <Space>
          <Avatar style={{ backgroundColor: '#1677ff' }}>{initials(member.displayName)}</Avatar>
          <span>
            <div style={{ fontWeight: 600 }}>
              {member.displayName}
              {member.userId === ownerId && (
                <Tag color="gold" style={{ marginLeft: 8 }}>
                  Owner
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
      title: 'Role',
      key: 'role',
      render: (_, member) =>
        isAdmin && member.userId !== ownerId ? (
          <Select
            size="small"
            style={{ width: 120 }}
            value={member.role}
            onChange={(value: WorkspaceRole) => void handleRoleChange(member, value)}
            options={ROLES.map((role) => ({ value: role, label: role }))}
          />
        ) : (
          <Tag color={ROLE_COLORS[member.role] ?? 'default'}>
            {member.userId === ownerId ? <LockOutlined /> : null} {member.role}
          </Tag>
        ),
    },
    {
      title: 'Joined',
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
            title={`Remove ${member.displayName} from the workspace?`}
            okText="Remove"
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
          Members {members.length > 0 && `(${members.length})`}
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
            Add member
          </Button>
        )}
      </Space>

      {!isAdmin && (
        <Typography.Paragraph type="secondary">Read-only view — only admins can manage members.</Typography.Paragraph>
      )}

      <Spin spinning={loading}>
        <Table<WorkspaceMemberDto>
          rowKey="userId"
          columns={columns}
          dataSource={members}
          pagination={false}
          locale={{ emptyText: 'No members found.' }}
        />
      </Spin>

      <Modal
        title="Add member"
        open={addOpen}
        onOk={() => void handleAdd()}
        confirmLoading={adding}
        onCancel={() => {
          setAddOpen(false);
          form.resetFields();
        }}
        okText="Add"
      >
        <Typography.Paragraph type="secondary" style={{ marginTop: 0 }}>
          The user must already have a TaskForge account. Enter their email address.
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
            label="Email"
            rules={[
              { required: true, message: 'Email is required.' },
              { type: 'email', message: 'Enter a valid email address.' },
            ]}
          >
            <Input placeholder="user@example.com" />
          </Form.Item>
          <Form.Item name="role" label="Role">
            <Select options={ROLES.map((role) => ({ value: role, label: role }))} />
          </Form.Item>
        </Form>
      </Modal>
    </div>
  );
}