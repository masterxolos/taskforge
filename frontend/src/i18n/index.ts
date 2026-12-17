import i18n from 'i18next';
import { initReactI18next } from 'react-i18next';
import dayjs from 'dayjs';
import 'dayjs/locale/tr';
import 'dayjs/locale/es';
import 'dayjs/locale/de';
import en from './locales/en.json';
import tr from './locales/tr.json';
import es from './locales/es.json';
import de from './locales/de.json';

export const LANG_KEY = 'taskforge_lang';

export const SUPPORTED_LANGUAGES = ['en', 'tr', 'es', 'de'] as const;
export type AppLanguage = (typeof SUPPORTED_LANGUAGES)[number];

/** Dil seçicide gösterilen yerel adlar (endonim — çevrilmez). */
export const LANGUAGE_NAMES: Record<AppLanguage, string> = {
  en: 'English',
  tr: 'Türkçe',
  es: 'Español',
  de: 'Deutsch',
};

/** Tarayıcı dil etiketini ("tr-TR", "es") desteklenen dillere eşler; desteklenmiyorsa null. */
export function detectBrowserLanguage(navigatorLanguage?: string): AppLanguage | null {
  const raw = navigatorLanguage ?? (typeof navigator !== 'undefined' ? navigator.language : '');
  const prefix = raw.toLowerCase().split('-')[0];
  return (SUPPORTED_LANGUAGES as readonly string[]).includes(prefix) ? (prefix as AppLanguage) : null;
}

export function getStoredLanguage(): AppLanguage | null {
  try {
    const stored = localStorage.getItem(LANG_KEY);
    return stored && (SUPPORTED_LANGUAGES as readonly string[]).includes(stored)
      ? (stored as AppLanguage)
      : null;
  } catch {
    return null;
  }
}

export function setStoredLanguage(lang: AppLanguage): void {
  try {
    localStorage.setItem(LANG_KEY, lang);
  } catch {
    // storage unavailable — ignore
  }
}

/**
 * İlk açılışta tarayıcı dili algılanır ve KAYDEDİLİR (kullanıcının istediği davranış);
 * sonraki açılışlarda kayıtlı değer kullanılır, hiçbiri yoksa İngilizceye düşülür.
 */
export function resolveInitialLanguage(): AppLanguage {
  const stored = getStoredLanguage();
  if (stored) return stored;

  const detected = detectBrowserLanguage();
  if (detected) {
    setStoredLanguage(detected);
    return detected;
  }
  return 'en';
}

/** Ayarlar sayfasından dil değiştirme: i18next + kalıcı kayıt + dayjs/antd yerelleşmesi. */
export function changeAppLanguage(lang: AppLanguage): void {
  setStoredLanguage(lang);
  applyDayjsLocale(lang);
  void i18n.changeLanguage(lang);
}

/** dayjs'in göreli zaman ve ay adı dilini uygular (fromNow / formatDueDate için). */
export function applyDayjsLocale(lang: AppLanguage): void {
  dayjs.locale(lang === 'en' ? 'en' : lang);
}

void i18n.use(initReactI18next).init({
  resources: {
    en: { translation: en },
    tr: { translation: tr },
    es: { translation: es },
    de: { translation: de },
  },
  lng: resolveInitialLanguage(),
  fallbackLng: 'en',
  interpolation: { escapeValue: false }, // React zaten kaçışlıyor
});

applyDayjsLocale(i18n.language as AppLanguage);

export default i18n;