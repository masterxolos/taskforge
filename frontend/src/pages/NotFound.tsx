import { Button, Result } from 'antd';
import { Link } from 'react-router-dom';
import { useTranslation } from 'react-i18next';

export default function NotFoundPage() {
  const { t } = useTranslation();
  return (
    <Result
      status="404"
      title="404"
      subTitle={t('notFound.subtitle')}
      extra={
        <Link to="/dashboard">
          <Button type="primary">{t('notFound.backToDashboard')}</Button>
        </Link>
      }
    />
  );
}