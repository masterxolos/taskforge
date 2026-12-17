import { useEffect, useState } from 'react';
import { useNavigate } from 'react-router-dom';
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
import { ACTIVITY_LABELS, PRIORITY_HEX, PRIORITY_META, STATUS_META, initials } from '../utils/labels';
import { fromNow } from '../utils/dates';

export default function DashboardPage() {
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
    return <Empty description="No dashboard data available." />;
  }

  const statusEntries = Object.entries(stats.tasksByStatus);
  const priorityEntries = Object.entries(stats.tasksByPriority);
  const maxStatus = Math.max(1, ...statusEntries.map(([, v]) => v));
  const maxPriority = Math.max(1, ...priorityEntries.map(([, v]) => v));

  return (
    <div>
      <Typography.Title level={4} style={{ marginTop: 0 }}>
        Dashboard
      </Typography.Title>

      <Row gutter={[16, 16]}>
        <Col xs={24} sm={12} lg={6}>
          <Card>
            <Statistic title="Total tasks" value={stats.totalTasks} prefix={<UnorderedListOutlined />} />
          </Card>
        </Col>
        <Col xs={24} sm={12} lg={6}>
          <Card>
            <Statistic
              title="Done"
              value={stats.doneTasks}
              prefix={<CheckCircleOutlined style={{ color: '#52c41a' }} />}
            />
          </Card>
        </Col>
        <Col xs={24} sm={12} lg={6}>
          <Card>
            <Statistic
              title="Overdue"
              value={stats.overdueCount}
              valueStyle={{ color: stats.overdueCount > 0 ? '#ff4d4f' : undefined }}
              prefix={<ClockCircleOutlined />}
            />
          </Card>
        </Col>
        <Col xs={24} sm={12} lg={6}>
          <Card>
            <Statistic
              title="Due soon (7 days)"
              value={stats.dueSoonCount}
              prefix={<FieldTimeOutlined style={{ color: '#fa8c16' }} />}
            />
          </Card>
        </Col>
      </Row>

      <Row gutter={[16, 16]} style={{ marginTop: 16 }}>
        <Col xs={24} lg={12}>
          <Card title="Tasks by status" size="small">
            {statusEntries.length === 0 ? (
              <Empty image={Empty.PRESENTED_IMAGE_SIMPLE} description="No tasks yet" />
            ) : (
              statusEntries.map(([status, count]) => (
                <div key={status} style={{ marginBottom: 12 }}>
                  <div style={{ display: 'flex', justifyContent: 'space-between', fontSize: 13 }}>
                    <span>{STATUS_META[status as keyof typeof STATUS_META]?.label ?? status}</span>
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
          <Card title="Tasks by priority" size="small">
            {priorityEntries.length === 0 ? (
              <Empty image={Empty.PRESENTED_IMAGE_SIMPLE} description="No tasks yet" />
            ) : (
              priorityEntries.map(([priority, count]) => (
                <div key={priority} style={{ marginBottom: 12 }}>
                  <div style={{ display: 'flex', justifyContent: 'space-between', fontSize: 13 }}>
                    <span>{PRIORITY_META[priority as keyof typeof PRIORITY_META]?.label ?? priority}</span>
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
          <Card title="Project progress" size="small">
            {stats.projects.length === 0 ? (
              <Empty image={Empty.PRESENTED_IMAGE_SIMPLE} description="No projects yet" />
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
          <Card title="Recent activity" size="small">
            {stats.recentActivity.length === 0 ? (
              <Empty image={Empty.PRESENTED_IMAGE_SIMPLE} description="No activity yet" />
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
                          <strong>{item.userDisplayName}</strong> {ACTIVITY_LABELS[item.action] ?? item.action}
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
          {stats.completedLast7Days} tasks completed in the last 7 days · {stats.myOpenTaskCount} open tasks
          assigned to you.{' '}
          <a onClick={() => navigate('/board')}>Go to board →</a>
        </Typography.Text>
      </div>
    </div>
  );
}