import { useEffect, useMemo, useState } from 'react';
import { useTranslation } from 'react-i18next';
import {
  Button,
  Checkbox,
  DatePicker,
  Divider,
  Form,
  Input,
  List,
  Modal,
  Popconfirm,
  Select,
  Space,
  Spin,
  Tag,
  Typography,
  message,
} from 'antd';
import { DeleteOutlined, PlusOutlined, SendOutlined } from '@ant-design/icons';
import type { Dayjs } from 'dayjs';
import * as tagsApi from '../api/tags';
import * as tasksApi from '../api/tasks';
import { extractErrorMessage } from '../api/errors';
import type {
  CommentDto,
  DependencyDto,
  SubtaskDto,
  TagDto,
  TaskDetailDto,
  TaskListDto,
  TaskPriority,
  WorkflowStatus,
  WorkspaceMemberDto,
} from '../api/types';
import { useAuth } from '../context/AuthContext';
import { PRIORITIES, STATUSES, STATUS_META } from '../utils/labels';
import { formatDueDate, fromNow, parseDueDate, toApiDueDate } from '../utils/dates';

interface TaskFormValues {
  title: string;
  description?: string;
  status: WorkflowStatus;
  priority: TaskPriority;
  assigneeId?: number | null;
  dueDate?: Dayjs | null;
  /** Serbest etiket adları (Select mode="tags"); kaydetmede id'lere çözülür. */
  tagLabels?: string[];
}

export interface TaskModalProps {
  open: boolean;
  /** Null → create mode (uses `projectId`). Non-null → edit mode. */
  task: TaskListDto | null;
  projectId: number | null;
  /** Serbest etiketlerin oluşturulabilmesi için gerekli (resolve ucu). */
  workspaceId: number | null;
  members: WorkspaceMemberDto[];
  tags: TagDto[];
  canWrite: boolean;
  onClose: () => void;
  onSaved: () => void;
}

export default function TaskModal({
  open,
  task,
  projectId,
  workspaceId,
  members,
  tags,
  canWrite,
  onClose,
  onSaved,
}: TaskModalProps) {
  const { t } = useTranslation();
  const isEdit = task != null;
  const [form] = Form.useForm<TaskFormValues>();
  const [detail, setDetail] = useState<TaskDetailDto | null>(null);
  const [comments, setComments] = useState<CommentDto[]>([]);
  const [loading, setLoading] = useState(false);
  const [saving, setSaving] = useState(false);

  // Subtask add input + dependency picker state.
  const [newSubtaskTitle, setNewSubtaskTitle] = useState('');
  const [addingSubtask, setAddingSubtask] = useState(false);
  const [depCandidateId, setDepCandidateId] = useState<number | null>(null);
  const [projectTasks, setProjectTasks] = useState<TaskListDto[]>([]);

  // Comment composer.
  const [commentText, setCommentText] = useState('');
  const [sendingComment, setSendingComment] = useState(false);

  const { user } = useAuth();

  // Load full detail (subtasks + dependencies) and comments when editing.
  useEffect(() => {
    if (!open || !task) {
      setDetail(null);
      setComments([]);
      return;
    }
    let cancelled = false;
    setLoading(true);
    Promise.all([tasksApi.getTask(task.id), tasksApi.listComments(task.id)])
      .then(([detailData, commentData]) => {
        if (cancelled) return;
        setDetail(detailData);
        setComments(commentData);
        form.setFieldsValue({
          title: detailData.title,
          description: detailData.description ?? '',
          status: detailData.status,
          priority: detailData.priority,
          assigneeId: detailData.assigneeId ?? undefined,
          dueDate: detailData.dueDate ? parseDueDate(detailData.dueDate) : null,
          tagLabels: detailData.tags.map((t) => t.name),
        });
      })
      .catch((err) => {
        if (!cancelled) message.error(extractErrorMessage(err));
      })
      .finally(() => {
        if (!cancelled) setLoading(false);
      });

    // Candidate tasks for the dependency picker (same project, exclude self).
    tasksApi
      .listTasks({ projectId: task.projectId, page: 1, pageSize: 100 })
      .then((result) => {
        if (!cancelled) setProjectTasks(result.items.filter((t) => t.id !== task.id));
      })
      .catch(() => {
        /* dependency picker just stays empty */
      });

    return () => {
      cancelled = true;
    };
  }, [open, task, form]);

  // Reset the create-mode form when opening without a task.
  useEffect(() => {
    if (open && !task) {
      form.setFieldsValue({
        title: '',
        description: '',
        status: 'Todo',
        priority: 'Medium',
        assigneeId: undefined,
        dueDate: null,
        tagLabels: [],
      });
    }
  }, [open, task, form]);

  const dependencyOptions = useMemo(() => {
    if (!detail) return [];
    const linked = new Set(detail.dependsOn.map((d) => d.dependsOnTaskId));
    return projectTasks
      .filter((item) => !linked.has(item.id))
      .map((item) => ({ value: item.id, label: `${item.title} (${t(`status.${item.status}`)})` }));
  }, [detail, projectTasks, t]);

  /** Serbest etiket adlarını id'ye çözer (var olanlar eşleşir, yenileri oluşturulur). */
  const resolveTagLabels = async (labels: string[] | undefined): Promise<number[]> => {
    const names = (labels ?? []).map((l) => l.trim()).filter(Boolean);
    if (names.length === 0) return [];
    if (workspaceId == null) throw new Error('Workspace is required to save tags.');
    const resolved = await tagsApi.resolveTags({ workspaceId, names });
    return resolved.map((t) => t.id);
  };

  const handleSave = async () => {
    try {
      const values = await form.validateFields();
      setSaving(true);
      const tagIds = await resolveTagLabels(values.tagLabels);

      if (isEdit && task) {
        // Edit: ALWAYS send every field explicitly; null clears the value.
        await tasksApi.updateTask(task.id, {
          title: values.title.trim(),
          description: values.description?.trim() || null,
          status: values.status,
          priority: values.priority,
          assigneeId: values.assigneeId ?? null,
          dueDate: toApiDueDate(values.dueDate),
          tagIds,
        });
        message.success(t('taskModal.updated'));
      } else {
        if (projectId == null) {
          message.error(t('taskModal.noProjectSelected'));
          return;
        }
        await tasksApi.createTask({
          projectId,
          title: values.title.trim(),
          description: values.description?.trim() || null,
          status: values.status,
          priority: values.priority,
          assigneeId: values.assigneeId ?? null,
          dueDate: toApiDueDate(values.dueDate),
          tagIds,
        });
        message.success(t('taskModal.created'));
      }

      onSaved();
      onClose();
    } catch (err) {
      if (err instanceof Error && err.message) message.error(extractErrorMessage(err));
    } finally {
      setSaving(false);
    }
  };

  const handleDelete = async () => {
    if (!task) return;
    try {
      await tasksApi.deleteTask(task.id);
      message.success(t('taskModal.deleted'));
      onSaved();
      onClose();
    } catch (err) {
      message.error(extractErrorMessage(err));
    }
  };

  // ---------- Subtasks ----------

  const toggleSubtask = async (subtask: SubtaskDto, isCompleted: boolean) => {
    try {
      await tasksApi.updateSubtask(subtask.id, { title: subtask.title, isCompleted });
      setDetail((prev) =>
        prev
          ? { ...prev, subtasks: prev.subtasks.map((s) => (s.id === subtask.id ? { ...s, isCompleted } : s)) }
          : prev,
      );
    } catch (err) {
      message.error(extractErrorMessage(err));
    }
  };

  const addSubtask = async () => {
    if (!task || !newSubtaskTitle.trim()) return;
    setAddingSubtask(true);
    try {
      const created = await tasksApi.createSubtask(task.id, { title: newSubtaskTitle.trim() });
      setDetail((prev) => (prev ? { ...prev, subtasks: [...prev.subtasks, created] } : prev));
      setNewSubtaskTitle('');
    } catch (err) {
      message.error(extractErrorMessage(err));
    } finally {
      setAddingSubtask(false);
    }
  };

  const removeSubtask = async (subtaskId: number) => {
    try {
      await tasksApi.deleteSubtask(subtaskId);
      setDetail((prev) => (prev ? { ...prev, subtasks: prev.subtasks.filter((s) => s.id !== subtaskId) } : prev));
    } catch (err) {
      message.error(extractErrorMessage(err));
    }
  };

  // ---------- Dependencies ----------

  const addDependency = async () => {
    if (!task || depCandidateId == null) return;
    try {
      const created = await tasksApi.addDependency(task.id, depCandidateId);
      setDetail((prev) => (prev ? { ...prev, dependsOn: [...prev.dependsOn, created] } : prev));
      setDepCandidateId(null);
    } catch (err) {
      // 409 → ProblemDetails detail explains circular/self/cross-project issues.
      message.error(extractErrorMessage(err));
    }
  };

  const removeDependency = async (dep: DependencyDto) => {
    try {
      await tasksApi.deleteDependency(dep.id);
      setDetail((prev) => (prev ? { ...prev, dependsOn: prev.dependsOn.filter((d) => d.id !== dep.id) } : prev));
    } catch (err) {
      message.error(extractErrorMessage(err));
    }
  };

  // ---------- Comments ----------

  const sendComment = async () => {
    if (!task || !commentText.trim()) return;
    setSendingComment(true);
    try {
      const created = await tasksApi.addComment(task.id, commentText.trim());
      setComments((prev) => [...prev, created]);
      setCommentText('');
    } catch (err) {
      message.error(extractErrorMessage(err));
    } finally {
      setSendingComment(false);
    }
  };

  const removeComment = async (commentId: number) => {
    try {
      await tasksApi.deleteComment(commentId);
      setComments((prev) => prev.filter((c) => c.id !== commentId));
    } catch (err) {
      message.error(extractErrorMessage(err));
    }
  };

  const footer = canWrite ? (
    <Space style={{ width: '100%', justifyContent: 'space-between' }}>
      {isEdit ? (
        <Popconfirm
          title={t('taskModal.deleteConfirmTitle')}
          description={t('taskModal.deleteConfirmDesc')}
          okText={t('common.delete')}
          okButtonProps={{ danger: true }}
          onConfirm={() => void handleDelete()}
        >
          <Button danger icon={<DeleteOutlined />}>
            {t('common.delete')}
          </Button>
        </Popconfirm>
      ) : (
        <span />
      )}
      <Space>
        <Button onClick={onClose}>{t('common.cancel')}</Button>
        <Button type="primary" loading={saving} onClick={() => void handleSave()}>
          {isEdit ? t('common.save') : t('common.create')}
        </Button>
      </Space>
    </Space>
  ) : (
    <Button onClick={onClose}>{t('common.close')}</Button>
  );

  return (
    <Modal
      open={open}
      onCancel={onClose}
      title={isEdit ? t('taskModal.editTitle') : t('taskModal.createTitle')}
      width={640}
      footer={footer}
      destroyOnClose
    >
      {loading ? (
        <div style={{ display: 'flex', justifyContent: 'center', padding: 40 }}>
          <Spin />
        </div>
      ) : (
        <>
          <Form form={form} layout="vertical">
            <Form.Item
              name="title"
              label={t('common.title')}
              rules={[{ required: true, message: t('taskModal.titleRequired') }]}
            >
              <Input maxLength={300} placeholder={t('taskModal.titlePlaceholder')} />
            </Form.Item>

            <Form.Item name="description" label={t('common.description')}>
              <Input.TextArea rows={3} maxLength={5000} placeholder={t('taskModal.descriptionPlaceholder')} />
            </Form.Item>

            <Space size="middle" wrap style={{ width: '100%' }}>
              <Form.Item name="status" label={t('common.status')} style={{ minWidth: 140 }}>
                <Select options={STATUSES.map((s) => ({ value: s, label: t(`status.${s}`) }))} />
              </Form.Item>
              <Form.Item name="priority" label={t('common.priority')} style={{ minWidth: 130 }}>
                <Select options={PRIORITIES.map((p) => ({ value: p, label: t(`priority.${p}`) }))} />
              </Form.Item>
              <div style={{ minWidth: 160 }}>
                <Form.Item name="assigneeId" label={t('common.assignee')} style={{ marginBottom: 4 }}>
                  <Select
                    allowClear
                    placeholder={t('common.unassigned')}
                    options={members.map((m) => ({ value: m.userId, label: m.displayName }))}
                  />
                </Form.Item>
                {user && members.some((m) => m.userId === user.id) && (
                  <Button
                    type="link"
                    size="small"
                    style={{ padding: 0, height: 'auto', fontSize: 12 }}
                    onClick={() => form.setFieldValue('assigneeId', user.id)}
                  >
                    {t('taskModal.assignToMe')}
                  </Button>
                )}
              </div>
              <Form.Item name="dueDate" label={t('common.dueDate')} style={{ minWidth: 150 }}>
                <DatePicker style={{ width: '100%' }} placeholder={t('taskModal.noDueDate')} />
              </Form.Item>
            </Space>

            <Form.Item name="tagLabels" label={t('common.tags')}>
              <Select
                mode="tags"
                tokenSeparators={[',']}
                placeholder={t('taskModal.tagsPlaceholder')}
                options={tags.map((t) => ({ value: t.name, label: t.name }))}
                style={{ width: '100%' }}
              />
            </Form.Item>
          </Form>

          {isEdit && detail && canWrite && (
            <>
              <Divider orientation="left" plain style={{ margin: '8px 0' }}>
                {t('taskModal.subtasksCount', {
                  done: detail.subtasks.filter((s) => s.isCompleted).length,
                  total: detail.subtasks.length,
                })}
              </Divider>
              <List
                size="small"
                dataSource={detail.subtasks}
                locale={{ emptyText: t('taskModal.noSubtasksYet') }}
                renderItem={(subtask) => (
                  <List.Item
                    actions={[
                      <Button
                        key="del"
                        type="text"
                        danger
                        size="small"
                        icon={<DeleteOutlined />}
                        onClick={() => void removeSubtask(subtask.id)}
                      />,
                    ]}
                  >
                    <Checkbox
                      checked={subtask.isCompleted}
                      onChange={(e) => void toggleSubtask(subtask, e.target.checked)}
                    >
                      <span style={{ textDecoration: subtask.isCompleted ? 'line-through' : undefined }}>
                        {subtask.title}
                      </span>
                    </Checkbox>
                  </List.Item>
                )}
              />
              <Space.Compact style={{ width: '100%', marginTop: 8 }}>
                <Input
                  placeholder={t('taskModal.addSubtaskPlaceholder')}
                  value={newSubtaskTitle}
                  maxLength={300}
                  onChange={(e) => setNewSubtaskTitle(e.target.value)}
                  onPressEnter={() => void addSubtask()}
                />
                <Button
                  type="primary"
                  icon={<PlusOutlined />}
                  loading={addingSubtask}
                  onClick={() => void addSubtask()}
                >
                  {t('common.add')}
                </Button>
              </Space.Compact>

              <Divider orientation="left" plain style={{ margin: '16px 0 8px' }}>
                {t('taskModal.dependenciesTitle')}
              </Divider>
              {detail.dependsOn.length === 0 ? (
                <Typography.Text type="secondary">{t('taskModal.notBlocked')}</Typography.Text>
              ) : (
                <List
                  size="small"
                  dataSource={detail.dependsOn}
                  renderItem={(dep) => (
                    <List.Item
                      actions={[
                        <Button
                          key="del"
                          type="text"
                          danger
                          size="small"
                          icon={<DeleteOutlined />}
                          onClick={() => void removeDependency(dep)}
                        />,
                      ]}
                    >
                      {t('taskModal.blockedBy')} <strong>{dep.dependsOnTitle}</strong>{' '}
                      <Tag color={STATUS_META[dep.dependsOnStatus].color}>{t(`status.${dep.dependsOnStatus}`)}</Tag>
                    </List.Item>
                  )}
                />
              )}
              <Space.Compact style={{ width: '100%', marginTop: 8 }}>
                <Select
                  style={{ width: '100%' }}
                  placeholder={t('taskModal.addDependencyPlaceholder')}
                  value={depCandidateId}
                  onChange={(value: number) => setDepCandidateId(value)}
                  options={dependencyOptions}
                  showSearch
                  optionFilterProp="label"
                />
                <Button type="primary" icon={<PlusOutlined />} disabled={depCandidateId == null} onClick={() => void addDependency()}>
                  {t('common.add')}
                </Button>
              </Space.Compact>

              <Divider orientation="left" plain style={{ margin: '16px 0 8px' }}>
                {t('taskModal.commentsCount', { count: comments.length })}
              </Divider>
              <List
                size="small"
                dataSource={comments}
                locale={{ emptyText: t('taskModal.noCommentsYet') }}
                renderItem={(comment) => (
                  <List.Item
                    actions={
                      user && (comment.authorId === user.id || selectedIsAdmin(members, user.id))
                        ? [
                            <Button
                              key="del"
                              type="text"
                              danger
                              size="small"
                              icon={<DeleteOutlined />}
                              onClick={() => void removeComment(comment.id)}
                            />,
                          ]
                        : []
                    }
                  >
                    <List.Item.Meta
                      title={
                        <span style={{ fontSize: 13 }}>
                          <strong>{comment.authorDisplayName}</strong>{' '}
                          <Typography.Text type="secondary" style={{ fontSize: 12, fontWeight: 400 }}>
                            {fromNow(comment.createdAt)}
                          </Typography.Text>
                        </span>
                      }
                      description={<span style={{ whiteSpace: 'pre-wrap' }}>{comment.content}</span>}
                    />
                  </List.Item>
                )}
              />
              <Space.Compact style={{ width: '100%', marginTop: 8 }}>
                <Input.TextArea
                  rows={2}
                  placeholder={t('taskModal.writeComment')}
                  value={commentText}
                  maxLength={2000}
                  onChange={(e) => setCommentText(e.target.value)}
                />
                <Button
                  type="primary"
                  icon={<SendOutlined />}
                  loading={sendingComment}
                  disabled={!commentText.trim()}
                  onClick={() => void sendComment()}
                >
                  {t('taskModal.send')}
                </Button>
              </Space.Compact>
            </>
          )}

          {isEdit && detail && !canWrite && (
            <>
              <Divider orientation="left" plain style={{ margin: '8px 0' }}>
                {t('taskModal.details')}
              </Divider>
              <Typography.Text type="secondary">
                {t('taskModal.dueLabel')}{' '}
                {detail.dueDate ? formatDueDate(detail.dueDate) : t('common.none')} ·{' '}
                {t('taskModal.readOnlyViewer')}
              </Typography.Text>
            </>
          )}
        </>
      )}
    </Modal>
  );
}

/** Admin check used for comment deletion rights (workspace admin can delete any comment). */
function selectedIsAdmin(members: WorkspaceMemberDto[], userId: number): boolean {
  return members.find((m) => m.userId === userId)?.role === 'Admin';
}