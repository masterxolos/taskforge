import { useEffect, useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import {
  Button,
  Card,
  Col,
  Empty,
  Form,
  Input,
  Modal,
  Popconfirm,
  Progress,
  Row,
  Space,
  Spin,
  Typography,
  message,
} from 'antd';
import { DeleteOutlined, EditOutlined, PlusOutlined } from '@ant-design/icons';
import * as projectsApi from '../api/projects';
import { extractErrorMessage } from '../api/errors';
import type { ProjectDto } from '../api/types';
import { useWorkspaces } from '../context/WorkspaceContext';

const PRESET_COLORS = ['#1677ff', '#52c41a', '#fa8c16', '#f5222d', '#722ed1', '#13c2c2', '#eb2f96', '#faad14'];

interface ProjectFormValues {
  name: string;
  description?: string;
}

export default function ProjectsPage() {
  const navigate = useNavigate();
  const { t } = useTranslation();
  const { selectedId, selectedWorkspace } = useWorkspaces();
  const [projects, setProjects] = useState<ProjectDto[]>([]);
  const [loading, setLoading] = useState(true);

  const [modalOpen, setModalOpen] = useState(false);
  const [editing, setEditing] = useState<ProjectDto | null>(null);
  const [saving, setSaving] = useState(false);
  const [colorValue, setColor] = useState<string>(PRESET_COLORS[0]);
  const [form] = Form.useForm<ProjectFormValues>();

  const canWrite = selectedWorkspace?.myRole === 'Admin' || selectedWorkspace?.myRole === 'Member';
  const isAdmin = selectedWorkspace?.myRole === 'Admin';

  const load = async () => {
    if (selectedId == null) return;
    setLoading(true);
    try {
      setProjects(await projectsApi.listProjects(selectedId));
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

  const openCreate = () => {
    setEditing(null);
    setColor(PRESET_COLORS[0]);
    form.setFieldsValue({ name: '', description: '' });
    setModalOpen(true);
  };

  const openEdit = (project: ProjectDto) => {
    setEditing(project);
    setColor(project.color || PRESET_COLORS[0]);
    form.setFieldsValue({
      name: project.name,
      description: project.description ?? '',
    });
    setModalOpen(true);
  };

  const handleSave = async () => {
    if (selectedId == null) return;
    try {
      const values = await form.validateFields();
      setSaving(true);
      if (editing) {
        await projectsApi.updateProject(editing.id, {
          name: values.name.trim(),
          description: values.description?.trim() || null,
          color: colorValue,
        });
        message.success(t('projects.updated'));
      } else {
        await projectsApi.createProject({
          workspaceId: selectedId,
          name: values.name.trim(),
          description: values.description?.trim() || null,
          color: colorValue,
        });
        message.success(t('projects.created'));
      }
      setModalOpen(false);
      await load();
    } catch (err) {
      if (err instanceof Error && err.message) message.error(extractErrorMessage(err));
    } finally {
      setSaving(false);
    }
  };

  const handleDelete = async (project: ProjectDto) => {
    try {
      await projectsApi.deleteProject(project.id);
      message.success(t('projects.deleted'));
      await load();
    } catch (err) {
      message.error(extractErrorMessage(err));
    }
  };

  if (loading) {
    return (
      <div style={{ display: 'flex', justifyContent: 'center', padding: 80 }}>
        <Spin size="large" />
      </div>
    );
  }

  return (
    <div>
      <Space style={{ width: '100%', justifyContent: 'space-between', marginBottom: 16 }}>
        <Typography.Title level={4} style={{ margin: 0 }}>
          {t('projects.title')}
        </Typography.Title>
        {canWrite && (
          <Button type="primary" icon={<PlusOutlined />} onClick={openCreate}>
            {t('projects.newProject')}
          </Button>
        )}
      </Space>

      {projects.length === 0 ? (
        <Empty description={t('projects.emptyState')}>
          {canWrite && (
            <Button type="primary" icon={<PlusOutlined />} onClick={openCreate}>
              {t('projects.createProject')}
            </Button>
          )}
        </Empty>
      ) : (
        <Row gutter={[16, 16]}>
          {projects.map((project) => {
            const percent =
              project.totalTasks > 0 ? Math.round((project.doneTasks / project.totalTasks) * 100) : 0;
            return (
              <Col key={project.id} xs={24} sm={12} lg={8} xl={6}>
                <Card
                  hoverable
                  onClick={() => navigate(`/board?projectId=${project.id}`)}
                  actions={
                    canWrite
                      ? [
                          <EditOutlined
                            key="edit"
                            onClick={(e) => {
                              e.stopPropagation();
                              openEdit(project);
                            }}
                          />,
                          ...(isAdmin
                            ? [
                                <Popconfirm
                                  key="delete"
                                  title={t('projects.deleteConfirm', { name: project.name })}
                                  description={t('projects.deleteWarning')}
                                  okText={t('common.delete')}
                                  okButtonProps={{ danger: true }}
                                  onConfirm={(e) => {
                                    e?.stopPropagation();
                                    void handleDelete(project);
                                  }}
                                  onCancel={(e) => e?.stopPropagation()}
                                >
                                  <DeleteOutlined onClick={(e) => e.stopPropagation()} />
                                </Popconfirm>,
                              ]
                            : []),
                        ]
                      : undefined
                  }
                >
                  <Card.Meta
                    title={
                      <Space>
                        <span
                          style={{
                            display: 'inline-block',
                            width: 12,
                            height: 12,
                            borderRadius: '50%',
                            backgroundColor: project.color,
                          }}
                        />
                        {project.name}
                      </Space>
                    }
                    description={
                      <div>
                        <Typography.Paragraph
                          type="secondary"
                          ellipsis={{ rows: 2 }}
                          style={{ minHeight: 40, marginBottom: 8 }}
                        >
                          {project.description || t('projects.noDescription')}
                        </Typography.Paragraph>
                        <Typography.Text style={{ fontSize: 12 }}>
                          {t('projects.tasksDone', { done: project.doneTasks, total: project.totalTasks })}
                        </Typography.Text>
                        <Progress percent={percent} size="small" />
                      </div>
                    }
                  />
                </Card>
              </Col>
            );
          })}
        </Row>
      )}

      <Modal
        title={editing ? t('projects.editProject') : t('projects.newProject')}
        open={modalOpen}
        onOk={() => void handleSave()}
        confirmLoading={saving}
        onCancel={() => setModalOpen(false)}
        okText={editing ? t('common.save') : t('common.create')}
      >
        <Form form={form} layout="vertical">
          <Form.Item
            name="name"
            label={t('common.name')}
            rules={[{ required: true, message: t('projects.projectNameRequired') }]}
          >
            <Input maxLength={150} placeholder={t('projects.namePlaceholder')} />
          </Form.Item>
          <Form.Item name="description" label={t('common.description')}>
            <Input.TextArea rows={3} maxLength={2000} placeholder={t('common.optional')} />
          </Form.Item>
          <Form.Item label={t('common.color')}>
            <Space align="center">
              {PRESET_COLORS.map((color) => (
                <span
                  key={color}
                  role="button"
                  aria-label={t('projects.pickColor', { color })}
                  onClick={() => setColor(color)}
                  style={{
                    display: 'inline-block',
                    width: 24,
                    height: 24,
                    borderRadius: '50%',
                    backgroundColor: color,
                    cursor: 'pointer',
                    border: colorValue === color ? '2px solid #fff' : '2px solid transparent',
                    outline: colorValue === color ? `2px solid ${color}` : 'none',
                  }}
                />
              ))}
              <Input
                type="color"
                style={{ width: 48, padding: 0 }}
                value={colorValue}
                onChange={(e) => setColor(e.target.value)}
              />
            </Space>
          </Form.Item>
        </Form>
      </Modal>
    </div>
  );
}