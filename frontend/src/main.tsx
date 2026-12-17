// React 19 uyumluluk yamas: antd v5'in statik message/notification/Modal metodları
// React 19 ile varsayilan olarak sessizce calismaz (resmi uyumluluk paketi). En uste import edilmeli.
import '@ant-design/v5-patch-for-react-19';
import { StrictMode } from 'react';
import { createRoot } from 'react-dom/client';
import { BrowserRouter } from 'react-router-dom';
import { ConfigProvider, theme as antdTheme } from 'antd';
import enUS from 'antd/locale/en_US';
import trTR from 'antd/locale/tr_TR';
import esES from 'antd/locale/es_ES';
import deDE from 'antd/locale/de_DE';
import type { Locale } from 'antd/es/locale';
// i18n side-effect: ilk açılışta tarayıcı dili algılanır/kaydedilir, dayjs locale uygulanır.
import './i18n';
import { useTranslation } from 'react-i18next';
import App from './App';
import { AuthProvider } from './context/AuthContext';
import { ThemeProvider, useTheme } from './context/ThemeContext';

const ANTD_LOCALES: Record<string, Locale> = {
  en: enUS,
  tr: trTR,
  es: esES,
  de: deDE,
};

function ThemedApp() {
  const { theme } = useTheme();
  // i18n.language değişince (Ayarlar → Dil) component yeniden render olur → antd locale güncellenir.
  const { i18n } = useTranslation();
  const lang = i18n.language.split('-')[0];
  return (
    <ConfigProvider
      locale={ANTD_LOCALES[lang] ?? enUS}
      theme={{
        algorithm: theme === 'dark' ? antdTheme.darkAlgorithm : antdTheme.defaultAlgorithm,
      }}
    >
      <AuthProvider>
        <BrowserRouter>
          <App />
        </BrowserRouter>
      </AuthProvider>
    </ConfigProvider>
  );
}

createRoot(document.getElementById('root')!).render(
  <StrictMode>
    <ThemeProvider>
      <ThemedApp />
    </ThemeProvider>
  </StrictMode>,
);