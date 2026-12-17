import { useState } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { Button, Card, Form, Input, Typography, message } from 'antd';
import { LockOutlined, MailOutlined, ProjectOutlined, UserOutlined } from '@ant-design/icons';
import { useAuth } from '../context/AuthContext';
import { extractErrorMessage } from '../api/errors';

export default function RegisterPage() {
  const navigate = useNavigate();
  const { t } = useTranslation();
  const { register } = useAuth();
  const [submitting, setSubmitting] = useState(false);
  const [form] = Form.useForm<{ email: string; password: string; displayName: string }>();

  const handleSubmit = async (values: { email: string; password: string; displayName: string }) => {
    setSubmitting(true);
    try {
      await register(values.email.trim(), values.password, values.displayName.trim());
      message.success(t('auth.accountCreated'));
      navigate('/dashboard', { replace: true });
    } catch (err) {
      message.error(extractErrorMessage(err));
    } finally {
      setSubmitting(false);
    }
  };

  return (
    <div
      style={{
        minHeight: '100vh',
        display: 'flex',
        alignItems: 'center',
        justifyContent: 'center',
        background: '#f0f2f5',
        padding: 16,
      }}
    >
      <Card style={{ width: 400, boxShadow: '0 4px 16px rgba(0,0,0,0.08)' }}>
        <div style={{ textAlign: 'center', marginBottom: 24 }}>
          <ProjectOutlined style={{ fontSize: 36, color: '#1677ff' }} />
          <Typography.Title level={3} style={{ margin: '8px 0 0' }}>
            {t('auth.registerTitle')}
          </Typography.Title>
          <Typography.Text type="secondary">{t('auth.registerSubtitle')}</Typography.Text>
        </div>

        <Form form={form} layout="vertical" onFinish={handleSubmit} requiredMark={false}>
          <Form.Item
            name="displayName"
            label={t('auth.displayName')}
            rules={[{ required: true, message: t('auth.displayNameRequired') }]}
          >
            <Input prefix={<UserOutlined />} placeholder="Ada Lovelace" maxLength={100} />
          </Form.Item>

          <Form.Item
            name="email"
            label={t('common.email')}
            rules={[
              { required: true, message: t('auth.emailRequired') },
              { type: 'email', message: t('auth.emailInvalid') },
            ]}
          >
            <Input prefix={<MailOutlined />} placeholder="you@example.com" autoComplete="email" />
          </Form.Item>

          <Form.Item
            name="password"
            label={t('common.password')}
            rules={[
              { required: true, message: t('auth.passwordRequired') },
              { min: 8, message: t('auth.passwordMin') },
            ]}
          >
            <Input.Password prefix={<LockOutlined />} placeholder={t('auth.passwordPlaceholderMin')} autoComplete="new-password" />
          </Form.Item>

          <Form.Item
            name="confirm"
            label={t('auth.confirmPassword')}
            dependencies={['password']}
            rules={[
              ({ getFieldValue }) => ({
                validator(_, value) {
                  if (!value || getFieldValue('password') === value) return Promise.resolve();
                  return Promise.reject(new Error(t('auth.passwordsMismatch')));
                },
              }),
            ]}
          >
            <Input.Password prefix={<LockOutlined />} placeholder={t('auth.repeatPassword')} autoComplete="new-password" />
          </Form.Item>

          <Form.Item>
            <Button type="primary" htmlType="submit" block loading={submitting}>
              {t('auth.createAccount')}
            </Button>
          </Form.Item>
        </Form>

        <Typography.Text type="secondary">
          {t('auth.haveAccount')} <Link to="/login">{t('auth.signIn')}</Link>
        </Typography.Text>
      </Card>
    </div>
  );
}