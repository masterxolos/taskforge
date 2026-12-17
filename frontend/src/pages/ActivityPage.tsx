import { useEffect, useState } from 'react';
import type { ReactNode } from 'react';
import { useTranslation } from 'react-i18next';
import { Avatar, Empty, List, Pagination, Spin, Typography, message } from 'antd';
import {
  BranchesOutlined,
  CheckCircleOutlined,
  CommentOutlined,
  DeleteOutlined,
  EditOutlined,
  PlusOutlined,
  TeamOutlined,
  UserAddOutlined,
} from '@ant-design/icons';
import * as activityApi from '../api/activity';
import { extractErrorMessage } from '../api/errors';
import type { ActivityLogDto, ActivityAction } from '../api/types';
import { useWorkspaces } from '../context/WorkspaceContext';
import { initials } from '../utils/labels';
import { fromNow } from '../utils/dates';

const ACTION_ICONS: Partial<Record<ActivityAction, ReactNode>> = {
  WorkspaceCreated: <PlusOutlined />,
  WorkspaceUpdated: <EditOutlined />,
  WorkspaceDeleted: <DeleteOutlined />,
  MemberAdded: <UserAddOutlined />,
  MemberRemoved: <TeamOutlined />,
  MemberRoleChanged: <TeamOutlined />,
  ProjectCreated: <PlusOutlined />,
  ProjectUpdated: <EditOutlined />,
  ProjectDeleted: <DeleteOutlined />,
  TaskCreated: <PlusOutlined />,
  TaskUpdated: <EditOutlined />,
  TaskDeleted: <DeleteOutlined />,
  TaskMoved: <BranchesOutlined />,
  SubtaskAdded: <CheckCircleOutlined />,
  SubtaskUpdated: <EditOutlined />,
  SubtaskDeleted: <DeleteOutlined />,
  DependencyAdded: <BranchesOutlined />,
  DependencyRemoved: <BranchesOutlined />,
  CommentAdded: <CommentOutlined />,
  CommentDeleted: <DeleteOutlined />,
  TagCreated: <PlusOutlined />,
  TagDeleted: <DeleteOutlined />,
};

export default function ActivityPage() {
  const { t } = useTranslation();
  const { selectedId } = useWorkspaces();
  const [items, setItems] = useState<ActivityLogDto[]>([]);
  const [total, setTotal] = useState(0);
  const [page, setPage] = useState(1);
  const [pageSize, setPageSize] = useState(20);
  const [loading, setLoading] = useState(false);

  useEffect(() => {
    if (selectedId == null) return;
    let cancelled = false;
    setLoading(true);
    activityApi
      .listActivity(selectedId, page, pageSize)
      .then((result) => {
        if (cancelled) return;
        setItems(result.items);
        setTotal(result.totalCount);
      })
      .catch((err) => {
        if (!cancelled) message.error(extractErrorMessage(err));
      })
      .finally(() => {
        if (!cancelled) setLoading(false);
      });
    return () => {
      cancelled = true;
    };
  }, [selectedId, page, pageSize]);

  return (
    <div>
      <Typography.Title level={4} style={{ marginTop: 0 }}>
        {t('nav.activity')}
      </Typography.Title>

      <Spin spinning={loading}>
        {items.length === 0 && !loading ? (
          <Empty description={t('activity.empty')} />
        ) : (
          <>
            <List
              dataSource={items}
              renderItem={(item) => (
                <List.Item>
                  <List.Item.Meta
                    avatar={<Avatar style={{ backgroundColor: '#1677ff' }}>{initials(item.userDisplayName)}</Avatar>}
                    title={
                      <span>
                        <strong>{item.userDisplayName}</strong>{' '}
                        {ACTION_ICONS[item.action] ?? null}{' '}
                        {t(`activity.${item.action}`, { defaultValue: item.action })}
                        {item.taskTitle ? (
                          <>
                            {' '}
                            <Typography.Text strong>"{item.taskTitle}"</Typography.Text>
                          </>
                        ) : null}
                      </span>
                    }
                    description={fromNow(item.createdAt)}
                  />
                </List.Item>
              )}
            />
            <div style={{ textAlign: 'right', marginTop: 16 }}>
              <Pagination
                current={page}
                pageSize={pageSize}
                total={total}
                showSizeChanger
                pageSizeOptions={[10, 20, 50]}
                onChange={(nextPage, nextPageSize) => {
                  setPage(nextPage);
                  setPageSize(nextPageSize);
                }}
              />
            </div>
          </>
        )}
      </Spin>
    </div>
  );
}