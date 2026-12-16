import { expect, type Page } from "@playwright/test";

export const SENHA = "senha-segura-123";

export function dadosNovos() {
  const sufixo = Math.random().toString(36).slice(2, 8);
  return { empresa: `Barbearia E2E ${sufixo}`, email: `dono-${sufixo}@teste.dev`, sufixo };
}

/** Cria uma empresa nova pela tela de cadastro e espera o painel abrir. */
export async function cadastrar(page: Page, dados = dadosNovos()) {
  await page.goto("/cadastro");
  await page.getByLabel("Nome da empresa").fill(dados.empresa);
  await page.getByLabel("Seu nome").fill("Zé Teste");
  await page.getByLabel("E-mail").fill(dados.email);
  await page.getByLabel("Senha").fill(SENHA);
  await page.getByRole("button", { name: "Criar conta" }).click();
  await expect(page.getByRole("heading", { name: "Olá, Zé" })).toBeVisible();
  return dados;
}
