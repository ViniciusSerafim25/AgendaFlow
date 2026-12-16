import { expect, test } from "@playwright/test";
import { cadastrar, SENHA } from "./apoio";

test("painel sem login manda para o login e volta para a tela pedida", async ({ page, browser }) => {
  const { email } = await cadastrar(page);

  const anonimo = await browser.newPage();
  await anonimo.goto("/painel/servicos");
  await expect(anonimo).toHaveURL(/\/entrar\?volta=%2Fpainel%2Fservicos/);
  await anonimo.getByLabel("E-mail").fill(email);
  await anonimo.getByLabel("Senha").fill(SENHA);
  await anonimo.getByRole("button", { name: "Entrar" }).click();
  await expect(anonimo.getByRole("heading", { name: "Serviços" })).toBeVisible();
  await anonimo.close();
});

test("a sessão sobrevive a recarregar a página (cookie de renovação), e o token nunca fica guardado no navegador", async ({ page }) => {
  await cadastrar(page);
  await page.getByRole("link", { name: "Clientes" }).first().click();
  await expect(page).toHaveURL(/\/painel\/clientes$/);
  await page.reload();
  await expect(page.getByRole("heading", { name: "Clientes" })).toBeVisible();

  const guardado = await page.evaluate(() => JSON.stringify({ ...localStorage, ...sessionStorage }) + document.cookie);
  expect(guardado).not.toMatch(/eyJ/); // nada de JWT em localStorage, sessionStorage ou cookie legível
});

test("endereço da página em uso: a tela sugere um livre", async ({ page, browser }) => {
  const { empresa } = await cadastrar(page);

  const outra = await browser.newPage();
  await outra.goto("/cadastro");
  await outra.getByLabel("Nome da empresa").fill(empresa);
  await outra.getByLabel("Seu nome").fill("Outro Dono");
  await outra.getByLabel("E-mail").fill(`outro-${Date.now()}@teste.dev`);
  await outra.getByLabel("Senha").fill(SENHA);
  await outra.getByRole("button", { name: "Criar conta" }).click();
  await expect(outra.getByText("Sugerimos este endereço livre.")).toBeVisible();
  await expect(outra.getByLabel("Endereço da sua página")).toHaveValue(/-2$/);
  await outra.getByRole("button", { name: "Criar conta" }).click();
  await expect(outra.getByRole("heading", { name: "Olá, Outro" })).toBeVisible();
  await outra.close();
});
