import { useEffect, useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { Card, Col, Empty, List, Progress, Row, Spin, Statistic, Typography, message } from 'antd';
import {
  CheckCircleOutlined,
  ClockCircleOutlined,
  FieldTimeOutlined,
  UnorderedListOutlined,
} from '@ant-design/icons';
import { getDashboardStats } from '../api/dashboard';
import { extractErrorMessage } from '../api/errors';
import type { DashboardStatsDto } from '../api/types';
import { useWorkspaces } from '../context/WorkspaceContext';
import { PRIORITY_HEX, initials } from '../utils/labels';
import { fromNow } from '../utils/dates';

export default function DashboardPage() {
  const { t } = useTranslation();
  const navigate = useNavigate();
  const { selectedId } = useWorkspaces();
  const [stats, setStats] = useState<DashboardStatsDto | null>(null);
  const [loading, setLoading] = useState(true);

  useEffect(() => {
    if (selectedId == null) return;
    let cancelled = false;
    setLoading(true);
    getDashboardStats(selectedId)
      .then((data) => {
        if (!cancelled) setStats(data);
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
  }, [selectedId]);

  if (loading) {
    return (
      <div style={{ display: 'flex', justifyContent: 'center', padding: 80 }}>
        <Spin size="large" />
      </div>
    );
  }

  if (!stats) {
    return <Empty description={t('dashboard.noData')} />;
  }

  const statusEntries = Object.entries(stats.tasksByStatus);
  const priorityEntries = Object.entries(stats.tasksByPriority);
  const maxStatus = Math.max(1, ...statusEntries.map(([, v]) => v));
  const maxPriority = Math.max(1, ...priorityEntries.map(([, v]) => v));

  return (
    <div>
      <Typography.Title level={4} style={{ marginTop: 0 }}>
        {t('dashboard.title')}
      </Typography.Title>

      <Row gutter={[16, 16]}>
        <Col xs={24} sm={12} lg={6}>
          <Card>
            <Statistic title={t('dashboard.totalTasks')} value={stats.totalTasks} prefix={<UnorderedListOutlined />} />
          </Card>
        </Col>
        <Col xs={24} sm={12} lg={6}>
          <Card>
            <Statistic
              title={t('status.Done')}
              value={stats.doneTasks}
              prefix={<CheckCircleOutlined style={{ color: '#52c41a' }} />}
            />
          </Card>
        </Col>
        <Col xs={24} sm={12} lg={6}>
          <Card>
            <Statistic
              title={t('dashboard.overdue')}
              value={stats.overdueCount}
              valueStyle={{ color: stats.overdueCount > 0 ? '#ff4d4f' : undefined }}
              prefix={<ClockCircleOutlined />}
            />
          </Card>
        </Col>
        <Col xs={24} sm={12} lg={6}>
          <Card>
            <Statistic
              title={t('dashboard.dueSoon')}
              value={stats.dueSoonCount}
              prefix={<FieldTimeOutlined style={{ color: '#fa8c16' }} />}
            />
          </Card>
        </Col>
      </Row>

      <Row gutter={[16, 16]} style={{ marginTop: 16 }}>
        <Col xs={24} lg={12}>
          <Card title={t('dashboard.byStatus')} size="small">
            {statusEntries.length === 0 ? (
              <Empty image={Empty.PRESENTED_IMAGE_SIMPLE} description={t('dashboard.noTasksYet')} />
            ) : (
              statusEntries.map(([status, count]) => (
                <div key={status} style={{ marginBottom: 12 }}>
                  <div style={{ display: 'flex', justifyContent: 'space-between', fontSize: 13 }}>
                    <span>{t(`status.${status}`, { defaultValue: status })}</span>
                    <span>{count}</span>
                  </div>
                  <Progress
                    percent={Math.round((count / maxStatus) * 100)}
                    showInfo={false}
                    strokeColor={
                      status === 'Done' ? '#52c41a' : status === 'InProgress' ? '#fa8c16' : '#1677ff'
                    }
                  />
                </div>
              ))
            )}
          </Card>
        </Col>

        <Col xs={24} lg={12}>
          <Card title={t('dashboard.byPriority')} size="small">
            {priorityEntries.length === 0 ? (
              <Empty image={Empty.PRESENTED_IMAGE_SIMPLE} description={t('dashboard.noTasksYet')} />
            ) : (
              priorityEntries.map(([priority, count]) => (
                <div key={priority} style={{ marginBottom: 12 }}>
                  <div style={{ display: 'flex', justifyContent: 'space-between', fontSize: 13 }}>
                    <span>{t(`priority.${priority}`, { defaultValue: priority })}</span>
                    <span>{count}</span>
                  </div>
                  <Progress
                    percent={Math.round((count / maxPriority) * 100)}
                    showInfo={false}
                    strokeColor={PRIORITY_HEX[priority as keyof typeof PRIORITY_HEX] ?? '#1677ff'}
                  />
                </div>
              ))
            )}
          </Card>
        </Col>
      </Row>

      <Row gutter={[16, 16]} style={{ marginTop: 16 }}>
        <Col xs={24} lg={12}>
          <Card title={t('dashboard.projectProgress')} size="small">
            {stats.projects.length === 0 ? (
              <Empty image={Empty.PRESENTED_IMAGE_SIMPLE} description={t('dashboard.noProjectsYet')} />
            ) : (
              stats.projects.map((project) => (
                <div key={project.id} style={{ marginBottom: 12 }}>
                  <div style={{ display: 'flex', justifyContent: 'space-between', fontSize: 13 }}>
                    <span>
                      <span
                        style={{
                          display: 'inline-block',
                          width: 10,
                          height: 10,
                          borderRadius: '50%',
                          backgroundColor: project.color,
                          marginRight: 6,
                        }}
                      />
                      {project.name}{' '}
                      <Typography.Text type="secondary">
                        ({project.doneTasks}/{project.totalTasks})
                      </Typography.Text>
                    </span>
                    <span>{project.progressPercent}%</span>
                  </div>
                  <Progress percent={project.progressPercent} showInfo={false} />
                </div>
              ))
            )}
          </Card>
        </Col>

        <Col xs={24} lg={12}>
          <Card title={t('dashboard.recentActivity')} size="small">
            {stats.recentActivity.length === 0 ? (
              <Empty image={Empty.PRESENTED_IMAGE_SIMPLE} description={t('dashboard.noActivityYet')} />
            ) : (
              <List
                dataSource={stats.recentActivity}
                renderItem={(item) => (
                  <List.Item style={{ paddingBlock: 8 }}>
                    <List.Item.Meta
                      avatar={
                        <span
                          style={{
                            display: 'inline-flex',
                            width: 32,
                            height: 32,
                            borderRadius: '50%',
                            background: '#1677ff',
                            color: '#fff',
                            alignItems: 'center',
                            justifyContent: 'center',
                            fontSize: 12,
                          }}
                        >
                          {initials(item.userDisplayName)}
                        </span>
                      }
                      title={
                        <span style={{ fontSize: 13 }}>
                          <strong>{item.userDisplayName}</strong>{' '}
                          {t(`activity.${item.action}`, { defaultValue: item.action })}
                          {item.taskTitle ? ` "${item.taskTitle}"` : ''}
                        </span>
                      }
                      description={<span style={{ fontSize: 12 }}>{fromNow(item.createdAt)}</span>}
                    />
                  </List.Item>
                )}
              />
            )}
          </Card>
        </Col>
      </Row>

      <div style={{ marginTop: 8 }}>
        <Typography.Text type="secondary" style={{ fontSize: 12 }}>
          {t('dashboard.footer', { completed: stats.completedLast7Days, open: stats.myOpenTaskCount })}{' '}
          <a onClick={() => navigate('/board')}>{t('dashboard.goToBoard')}</a>
        </Typography.Text>
      </div>
    </div>
  );
}