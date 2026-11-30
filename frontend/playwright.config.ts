import { defineConfig } from '@playwright/test';

const uiPort = Number(process.env['PLAYWRIGHT_DEMO_UI_PORT'] ?? 4200);
const baseURL = `http://127.0.0.1:${uiPort}`;

export default defineConfig({
  testDir: './e2e',
  testIgnore: ['paginacao-fixture.spec.ts', '**/modo-local.spec.ts', '**/*.local.spec.ts'],
  fullyParallel: true,
  forbidOnly: true,
  retries: 0,
  workers: 2,
  reporter: 'list',
  use: {
    baseURL,
    browserName: 'chromium',
    trace: 'retain-on-failure',
    screenshot: 'only-on-failure',
  },
  projects: [
    { name: 'chromium-1366x768', use: { viewport: { width: 1366, height: 768 } } },
    { name: 'chromium-390x844', use: { viewport: { width: 390, height: 844 } } },
  ],
  webServer: {
    command: `node ./node_modules/@angular/cli/bin/ng.js serve --host 127.0.0.1 --port ${uiPort}`,
    url: baseURL,
    reuseExistingServer: false,
    timeout: 120_000,
  },
});
