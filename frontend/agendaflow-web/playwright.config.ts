import { defineConfig, devices } from "@playwright/test";

/**
 * Ponta a ponta: navegador real → Next → API .NET → SQL Server de desenvolvimento.
 * Pré-requisitos: `docker compose -f docker-compose.dev.yml up -d` e a chave Jwt:Chave em user-secrets (ver README).
 * No CI o banco vem de um service container e a chave, de uma variável de ambiente (Jwt__Chave).
 * Sobe a API e o Next sozinho (ou reaproveita os que já estiverem rodando).
 */
export default defineConfig({
  testDir: "./e2e",
  fullyParallel: true,
  retries: process.env.CI ? 1 : 0,
  reporter: [["list"], ["html", { open: "never" }]],
  use: {
    baseURL: "http://localhost:3100",
    locale: "pt-BR",
    trace: "retain-on-failure",
    screenshot: "only-on-failure",
  },
  projects: [
    { name: "desktop", use: { ...devices["Desktop Chrome"] }, testIgnore: /celular/ },
    { name: "celular", use: { ...devices["Pixel 7"] }, testMatch: /celular/ },
  ],
  webServer: [
    {
      command: "dotnet run --project ../../backend/AgendaFlow.Api --launch-profile http",
      // Vários cadastros, logins e marcações seguidos do mesmo IP: o limite de produção (10/min) derrubaria os testes.
      env: { Limites__AuthPorMinuto: "1000", Limites__PublicoAlteracoesPorMinuto: "1000" },
      url: "http://127.0.0.1:5180/api/health",
      reuseExistingServer: true,
      timeout: 180_000,
    },
    {
      // No CI, o site já foi compilado (`npm run build`): o servidor de produção não compila páginas na primeira visita.
      command: process.env.CI ? "npm start" : "npm run dev",
      url: "http://localhost:3100",
      reuseExistingServer: true,
      timeout: 120_000,
    },
  ],
});
