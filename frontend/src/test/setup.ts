// React 19 uyumluluk yamas — antd statik message/notification testlerde de renderolsun (main.tsx ile aynı).
import '@ant-design/v5-patch-for-react-19';
import '@testing-library/jest-dom/vitest';
// i18next önbelleğe alınmış kaynaklarla senkron initialize edilir; testler İngilizce render eder.
import '../i18n';
import { afterEach } from 'vitest';
import { cleanup } from '@testing-library/react';

// Vitest runs without `globals: true`, so RTL cannot auto-register cleanup.
afterEach(() => {
  cleanup();
});

// antd responsive components rely on matchMedia; jsdom does not implement it.
if (!window.matchMedia) {
  Object.defineProperty(window, 'matchMedia', {
    writable: true,
    value: (query: string) => ({
      matches: false,
      media: query,
      onchange: null,
      addListener: () => {},
      removeListener: () => {},
      addEventListener: () => {},
      removeEventListener: () => {},
      dispatchEvent: () => false,
    }),
  });
}

// rc-resize-observer (used by antd) needs ResizeObserver.
class ResizeObserverMock {
  observe() {}
  unobserve() {}
  disconnect() {}
}
if (!('ResizeObserver' in globalThis)) {
  (globalThis as Record<string, unknown>).ResizeObserver = ResizeObserverMock;
}

// antd Calendar / some components use getComputedStyle animations; keep defaults.