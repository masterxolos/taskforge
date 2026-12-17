import { afterEach, beforeEach, describe, expect, it } from 'vitest';
import i18n from './index';
import {
  LANG_KEY,
  LANGUAGE_NAMES,
  SUPPORTED_LANGUAGES,
  detectBrowserLanguage,
  getStoredLanguage,
  resolveInitialLanguage,
  setStoredLanguage,
} from './index';

describe('detectBrowserLanguage', () => {
  it('maps regional tags to the base supported language', () => {
    expect(detectBrowserLanguage('tr-TR')).toBe('tr');
    expect(detectBrowserLanguage('es-419')).toBe('es');
    expect(detectBrowserLanguage('de-DE')).toBe('de');
    expect(detectBrowserLanguage('en-US')).toBe('en');
  });

  it('is case-insensitive', () => {
    expect(detectBrowserLanguage('TR-tr')).toBe('tr');
  });

  it('returns null for unsupported languages', () => {
    expect(detectBrowserLanguage('fr-FR')).toBeNull();
    expect(detectBrowserLanguage('ja')).toBeNull();
    expect(detectBrowserLanguage('')).toBeNull();
  });
});

describe('stored language persistence', () => {
  beforeEach(() => {
    localStorage.clear();
  });

  afterEach(() => {
    localStorage.clear();
  });

  it('round-trips through localStorage', () => {
    expect(getStoredLanguage()).toBeNull();
    setStoredLanguage('de');
    expect(localStorage.getItem(LANG_KEY)).toBe('de');
    expect(getStoredLanguage()).toBe('de');
  });

  it('ignores invalid stored values', () => {
    localStorage.setItem(LANG_KEY, 'klingon');
    expect(getStoredLanguage()).toBeNull();
  });
});

describe('resolveInitialLanguage', () => {
  beforeEach(() => {
    localStorage.clear();
  });

  afterEach(() => {
    localStorage.clear();
  });

  it('prefers the stored language over browser detection', () => {
    setStoredLanguage('es');
    expect(resolveInitialLanguage()).toBe('es');
  });

  it('detects and PERSISTS the browser language on first run', () => {
    // jsdom navigator.language is typically "en-US"; force a Turkish one.
    Object.defineProperty(navigator, 'language', { value: 'tr-TR', configurable: true });
    expect(resolveInitialLanguage()).toBe('tr');
    expect(getStoredLanguage()).toBe('tr'); // first detection is saved (user requirement)
  });

  it('falls back to English when nothing can be detected', () => {
    Object.defineProperty(navigator, 'language', { value: 'fr-FR', configurable: true });
    expect(resolveInitialLanguage()).toBe('en');
    expect(getStoredLanguage()).toBeNull(); // fallback is NOT persisted
  });
});

describe('locale resources', () => {
  it('ships all four supported languages with identical top-level sections', () => {
    const en = i18n.getResourceBundle('en', 'translation') as Record<string, unknown>;
    for (const lang of SUPPORTED_LANGUAGES) {
      const bundle = i18n.getResourceBundle(lang, 'translation') as Record<string, unknown>;
      expect(Object.keys(bundle).sort()).toEqual(Object.keys(en).sort());
    }
  });

  it('has a native name for every supported language', () => {
    for (const lang of SUPPORTED_LANGUAGES) {
      expect(LANGUAGE_NAMES[lang]).toBeTruthy();
    }
    expect(LANGUAGE_NAMES.tr).toBe('Türkçe');
  });
});