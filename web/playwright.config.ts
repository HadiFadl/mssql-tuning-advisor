import { defineConfig, devices } from '@playwright/test';

const fixture = process.env.ADVISOR_FIXTURE ?? 'raw';
const apiConfiguration = process.env.ADVISOR_API_CONFIG ?? 'Debug';
const apiPort = 5081;
const webPort = 4173;
const apiTarget = `http://127.0.0.1:${apiPort}`;
const webBaseUrl = `http://127.0.0.1:${webPort}`;

export default defineConfig({
  testDir: './e2e',
  fullyParallel: false,
  forbidOnly: Boolean(process.env.CI),
  retries: process.env.CI ? 1 : 0,
  workers: 1,
  reporter: process.env.CI ? [['list'], ['html', { open: 'never' }]] : [['list']],
  timeout: 45_000,
  expect: { timeout: 10_000 },
  use: {
    baseURL: webBaseUrl,
    trace: 'retain-on-failure',
    screenshot: 'only-on-failure',
    video: 'off',
  },
  projects: [
    {
      name: 'chromium',
      use: { ...devices['Desktop Chrome'], viewport: { width: 1440, height: 1000 } },
    },
  ],
  webServer: [
    {
      command:
        `dotnet run --project ../src/Advisor.Api --configuration ${apiConfiguration} --no-launch-profile -- --urls ${apiTarget}`,
      url: `${apiTarget}/health`,
      reuseExistingServer: !process.env.CI,
      timeout: 120_000,
      env: {
        ...process.env,
        Advisor__Demo__Fixture: fixture,
      },
    },
    {
      command: `npm run preview -- --port ${webPort} --strictPort`,
      url: webBaseUrl,
      reuseExistingServer: !process.env.CI,
      timeout: 60_000,
      env: {
        ...process.env,
        VITE_API_TARGET: apiTarget,
      },
    },
  ],
});
