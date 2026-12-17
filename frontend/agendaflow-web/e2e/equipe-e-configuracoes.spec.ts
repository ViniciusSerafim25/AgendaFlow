import { expect, test, type APIRequestContext } from "@playwright/test";
import { diaFuturo, empresaComAgenda } from "./apoio";

/** Pedido pela página pública, como um cliente faria (sem login). Devolve o status com que entrou. */
async function pedidoPublico(requisicoes: APIRequestContext, slug: string, servicoId: string, inicio: string): Promise<string> {
  const r = await requisicoes.post(`/api/publico/${slug}/agendamentos`, {
    data: { servicoId, profissionalId: null, inicio, nome: "Maria Cliente", telefone: "11988887777", email: null, observacoes: null },
  });
  expect(r.ok(), await r.text()).toBeTruthy();
  return (await r.json()).agendamento.status;
}

test("dono convida a recepção pelo link; a recepção não vê configurações e perde o acesso ao ser desativada", async ({ page, browser, baseURL }) => {
  test.setTimeout(90_000);
  await empresaComAgenda(page.request);
  const email = `rita-${Math.random().toString(36).slice(2, 8)}@teste.dev`;

  await page.goto("/painel/equipe");
  await expect(page.getByText("(você)")).toBeVisible();
  await page.getByRole("button", { name: "Convidar pessoa" }).click();
  const dialogo = page.getByRole("dialog");
  await dialogo.getByLabel("Nome").fill("Rita Recepção");
  await dialogo.getByLabel("E-mail").fill(email);
  await dialogo.getByRole("button", { name: "Criar convite" }).click();
  const link = await page.getByRole("textbox", { name: "Link de convite" }).inputValue();
  expect(link).toMatch(/\/convite#email=.+&token=.+/);
  await page.getByRole("button", { name: "Pronto" }).click();
  await expect(page.getByRole("listitem").filter({ hasText: "Rita Recepção" })).toContainText("Convite pendente");

  // A pessoa abre o link em outro navegador, cria a senha e já entra.
  const outro = await browser.newContext({ baseURL });
  const rita = await outro.newPage();
  await rita.goto(link.replace(/^https?:\/\/[^/]+/, ""));
  await expect(rita.getByText(email)).toBeVisible();
  await rita.getByLabel("Crie uma senha").fill("senha-da-rita-1");
  await rita.getByLabel("Repita a senha").fill("senha-da-rita-1");
  await rita.getByRole("button", { name: "Criar senha e entrar" }).click();
  await expect(rita.getByRole("heading", { name: "Olá, Rita" })).toBeVisible();
  await expect(rita.getByRole("heading", { name: "Hoje" })).toBeVisible();
  // Recepção: sem números do mês, sem configurações e sem equipe.
  await expect(rita.getByRole("heading", { name: "Números do mês" })).toHaveCount(0);
  const menu = rita.getByRole("navigation", { name: "Principal" }).first();
  await expect(menu.getByRole("link", { name: "Agenda" })).toBeVisible();
  await expect(menu.getByRole("link", { name: "Configurações" })).toHaveCount(0);
  await rita.goto("/painel/configuracoes");
  await expect(rita.getByText("Só o dono da empresa acessa esta tela.")).toBeVisible();

  // O dono vê o convite aceito e desativa.
  await page.reload();
  const linha = page.getByRole("listitem").filter({ hasText: "Rita Recepção" });
  await expect(linha).toContainText("Ativo");
  await linha.getByRole("button", { name: "Desativar Rita Recepção" }).click();
  await page.getByRole("button", { name: "Desativar acesso" }).click();
  await expect(linha).toContainText("Desativado");

  // Do lado da Rita, a sessão acabou: recarregar leva ao login, e entrar de novo não funciona.
  await rita.reload();
  await expect(rita).toHaveURL(/\/entrar/);
  await rita.getByLabel("E-mail").fill(email);
  await rita.getByLabel("Senha").fill("senha-da-rita-1");
  await rita.getByRole("button", { name: "Entrar" }).click();
  await expect(rita.getByRole("alert").filter({ hasText: "desativado" })).toBeVisible();
  await outro.close();
});

test("pedido da página aparece no início e é confirmado ali; ligar a confirmação automática vale para o próximo", async ({ page, request }) => {
  test.setTimeout(90_000);
  const e = await empresaComAgenda(page.request);
  const dia = diaFuturo();
  expect(await pedidoPublico(request, e.slug, e.servico.id, `${dia}T10:00`)).toBe("Pendente");

  await page.goto("/painel");
  const pedidos = page.getByRole("region", { name: /Pedidos para confirmar/ });
  await expect(pedidos.getByRole("listitem")).toHaveCount(1);
  await expect(pedidos).toContainText("Maria Cliente");
  await pedidos.getByRole("button", { name: /^Confirmar Maria Cliente/ }).click();
  await expect(page.getByText("Horário de Maria confirmado.")).toBeVisible();
  await expect(pedidos.getByText("Nada esperando confirmação.")).toBeVisible();

  // O histórico da cliente mostra o agendamento (o telefone dela já estava cadastrado).
  await page.getByRole("link", { name: "Clientes" }).first().click();
  await page.getByRole("button", { name: "Histórico de Maria Cliente" }).click();
  const historico = page.getByRole("dialog");
  await expect(historico.getByRole("list", { name: "Agendamentos de Maria Cliente" }).getByRole("listitem")).toHaveCount(1);
  await expect(historico).toContainText("Confirmado");
  await expect(historico).toContainText("pela página");
  await page.keyboard.press("Escape");

  // Configurações: nome novo e confirmação automática.
  await page.getByRole("link", { name: "Configurações" }).first().click();
  await expect(page.getByText(`/empresa/${e.slug}`)).toBeVisible(); // endereço fixo, só leitura
  await page.getByLabel("Nome da empresa").fill(`${e.empresa} Centro`);
  await page.getByLabel("Confirmar os pedidos automaticamente").check();
  await page.getByRole("button", { name: "Salvar configurações" }).click();
  await expect(page.getByText("Configurações salvas.")).toBeVisible();
  await expect(page.getByText(`${e.empresa} Centro`).first()).toBeVisible(); // o menu mostra o nome novo

  expect(await pedidoPublico(request, e.slug, e.servico.id, `${dia}T11:00`)).toBe("Confirmado");
});
