import { defineConfig } from '@playwright/test'

const baseURL = 'http://127.0.0.1:4173'

export default defineConfig({
  testDir: './tests',
  testMatch: '**/*.spec.ts',
  forbidOnly: true,
  use: { baseURL, browserName: 'chromium' },
  webServer: [{
    command: 'vite preview --host 127.0.0.1 --port 4173 --strictPort',
    url: baseURL,
    reuseExistingServer: false,
  }, {
    // Las pruebas de consentimiento y carta vacía sustituyen datos en memoria con Vite.
    command: 'vite --host 127.0.0.1 --port 5186 --strictPort',
    url: 'http://127.0.0.1:5186',
    reuseExistingServer: false,
  }],
  projects: [
    { width: 320, height: 568 },
    { width: 390, height: 844 },
    { width: 768, height: 1024 },
    { width: 1440, height: 900 },
  ].map(viewport => ({
    name: `chromium-${viewport.width}`,
    use: { viewport },
  })),
})
