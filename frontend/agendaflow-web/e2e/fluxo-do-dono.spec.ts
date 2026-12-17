import { expect, test } from "@playwright/test";
import { cadastrar, SENHA } from "./apoio";

test("dono configura a empresa do zero: serviço, profissional com grade, cliente; sai e entra de novo", async ({ page }) => {
  test.setTimeout(90_000); // fluxo longo; em modo dev cada tela compila na primeira visita
  const { email, empresa } = await cadastrar(page);
  await expect(page.getByText(empresa).first()).toBeVisible();
  await expect(page.getByText("Alguns passos para deixar sua agenda pronta")).toBeVisible();

  // Serviço
  await page.getByRole("link", { name: "Serviços" }).first().click();
  await expect(page.getByText("Nenhum serviço cadastrado.")).toBeVisible();
  await page.getByRole("button", { name: "Novo serviço" }).click();
  await page.getByLabel("Nome do serviço").fill("Corte masculino");
  await page.getByLabel("Duração").selectOption("45");
  await page.getByLabel("Intervalo depois").selectOption("15");
  await page.getByLabel("Preço (R$)").fill("5990");
  await expect(page.getByText("Ocupa 1h na agenda do profissional.")).toBeVisible();
  await page.getByRole("button", { name: "Cadastrar serviço" }).click();
  await expect(page.getByText("Corte masculino cadastrado.")).toBeVisible();
  const linhaServico = page.getByRole("list", { name: "Serviços" }).getByRole("listitem");
  await expect(linhaServico).toContainText("45 min + 15 min de intervalo");
  await expect(linhaServico).toContainText("R$ 59,90");

  // Profissional: cadastra e cai direto na configuração
  await page.getByRole("link", { name: "Profissionais" }).first().click();
  await page.getByRole("button", { name: "Novo profissional" }).click();
  await page.getByRole("dialog").getByLabel("Nome", { exact: true }).fill("João Barbeiro");
  await page.getByRole("button", { name: "Cadastrar e configurar" }).click();
  // Primeira visita a uma rota dinâmica: em modo dev ela compila agora, e com os outros testes em paralelo demora.
  await expect(page.getByRole("heading", { name: /João Barbeiro/ })).toBeVisible({ timeout: 20_000 });

  await page.getByRole("checkbox", { name: /Corte masculino/ }).check();
  await page.getByRole("button", { name: "Salvar serviços" }).click();
  await expect(page.getByText("Serviços salvos.")).toBeVisible();

  // Grade: segunda 09–12 e 13–17, copiada para os dias úteis
  await page.getByRole("checkbox", { name: "Segunda" }).check();
  await page.getByLabel("Segunda, fim da faixa 1").fill("12:00");
  await page.getByRole("button", { name: /\+ Faixa/ }).click();
  await page.getByRole("button", { name: "Copiar para terça a sexta" }).click();
  await expect(page.getByText("35 horas por semana")).toBeVisible();
  await page.getByRole("button", { name: "Salvar grade" }).click();
  await expect(page.getByText("Grade salva.")).toBeVisible();

  // Grade sobreposta: a API recusa e a mensagem aparece
  await page.getByLabel("Segunda, início da faixa 2").fill("11:00");
  await page.getByRole("button", { name: "Salvar grade" }).click();
  await expect(page.getByRole("alert").filter({ hasText: "sobrepostas" })).toBeVisible();
  await page.getByRole("button", { name: "Descartar" }).click();

  // Cliente, e telefone repetido oferece abrir o existente
  await page.getByRole("link", { name: "Clientes" }).first().click();
  await page.getByRole("button", { name: "Novo cliente" }).click();
  await page.getByRole("dialog").getByLabel("Nome", { exact: true }).fill("Maria Souza");
  await page.getByLabel("Telefone (WhatsApp)").fill("11987654321");
  await expect(page.getByLabel("Telefone (WhatsApp)")).toHaveValue("(11) 98765-4321");
  await page.getByRole("button", { name: "Cadastrar cliente" }).click();
  await expect(page.getByText("Maria Souza cadastrado.")).toBeVisible();

  await page.getByRole("button", { name: "Novo cliente" }).click();
  await page.getByRole("dialog").getByLabel("Nome", { exact: true }).fill("Outra Pessoa");
  await page.getByLabel("Telefone (WhatsApp)").fill("(11) 98765-4321");
  await page.getByRole("button", { name: "Cadastrar cliente" }).click();
  await expect(page.getByText("Este telefone já é do cliente Maria Souza.")).toBeVisible();
  await page.getByRole("button", { name: "Abrir o cadastro desse cliente" }).click();
  await expect(page.getByRole("heading", { name: "Editar cliente" })).toBeVisible();
  await expect(page.getByRole("dialog").getByLabel("Nome", { exact: true })).toHaveValue("Maria Souza");
  await page.keyboard.press("Escape");

  await page.getByRole("searchbox", { name: "Buscar clientes" }).fill("9876");
  await expect(page.getByRole("list", { name: "Clientes" }).getByRole("listitem")).toHaveCount(1);

  // Com serviço, profissional e grade prontos, os primeiros passos somem e o Início mostra o dia e o mês
  await page.getByRole("link", { name: "Início" }).first().click();
  await expect(page.getByRole("heading", { name: "Hoje" })).toBeVisible();
  await expect(page.getByRole("heading", { name: "Números do mês" })).toBeVisible();
  await expect(page.getByText("Alguns passos para deixar sua agenda pronta")).toHaveCount(0);

  // Sai e entra de novo
  await page.getByRole("button", { name: "Sair" }).first().click();
  await expect(page).toHaveURL(/\/entrar/);
  // Telas visitadas antes (cadastro) continuam no DOM, escondidas: só os campos visíveis.
  await page.getByLabel("E-mail").filter({ visible: true }).fill(email);
  await page.getByLabel("Senha").filter({ visible: true }).fill("senha-errada");
  await page.getByRole("button", { name: "Entrar" }).click();
  await expect(page.getByRole("alert").filter({ hasText: "incorretos" })).toBeVisible();
  await page.getByLabel("Senha").filter({ visible: true }).fill(SENHA);
  await page.getByRole("button", { name: "Entrar" }).click();
  await expect(page.getByRole("heading", { name: "Olá, Zé" })).toBeVisible();
});
