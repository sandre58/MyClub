import { defineConfig } from 'vitest/config';
import react from '@vitejs/plugin-react';
import { prePaintThemeHtmlPlugin } from './plugins/prePaintThemeHtml.ts';

// Dev only: the browser calls /api on the Vite origin and Vite forwards to the
// ASP.NET Host, so no CORS is needed in development.
const apiProxyTarget =
  process.env.VITE_API_PROXY_TARGET ?? 'http://localhost:5287';

export default defineConfig({
  plugins: [react(), prePaintThemeHtmlPlugin()],
  resolve: {
    // Prevent duplicate React when both `react-dom/client` and `react-dom` (createPortal) are imported.
    dedupe: ['react', 'react-dom'],
  },
  optimizeDeps: {
    include: ['react', 'react-dom', 'react-dom/client'],
  },
  server: {
    proxy: {
      '/api/': { target: apiProxyTarget, changeOrigin: true },
    },
  },
  test: {
    environment: 'jsdom',
    setupFiles: ['./src/test/setup.tsx'],
    css: false,
    exclude: ['**/node_modules/**', '**/dist/**', '**/e2e/**'],
    coverage: {
      provider: 'v8',
      reporter: ['text', 'text-summary', 'html'],
      reportsDirectory: './coverage',
      include: ['src/**/*.{ts,tsx}'],
      exclude: [
        'src/**/*.test.{ts,tsx}',
        'src/test/**',
        'src/main.tsx',
        'src/vite-env.d.ts',
      ],
      // Measurement only — no CI-blocking thresholds.
    },
  },
});
