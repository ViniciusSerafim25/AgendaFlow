import { expect, test, type Page } from "@playwright/test";
import { diaFuturo, empresaComAgenda } from "./apoio";

/** Na visão dia, clica no espaço vazio da coluna do profissional, no horário pedido (grade começa às 08:00). */
async function clicarHorario(page: Page, profissionalId: string, hora: string) {
  const [h, m] = hora.split(":").map(Number);
  const minutos = h * 60 + m - 8 * 60;
  await page.getByTestId(`coluna-${profissionalId}`).click({ position: { x: 30, y: minutos * 1.2 + 4 } });
}

const cartao = (page: Page, hora: string) => page.getByRole("button", { name: new RegExp(`^${hora} Maria Cliente, Corte`) });

test("marca clicando na grade, recebe o conflito, remarca e cancela", async ({ page }) => {
  test.setTimeout(90_000);
  const e = await empresaComAgenda(page.request);
  const dia = diaFuturo();
  await page.goto(`/painel/agenda?visao=dia&data=${dia}`);
  await expect(page.getByTestId(`coluna-${e.joao.id}`)).toBeVisible();

  // Clique no horário vazio: o formulário já vem com o profissional e o horário.
  await clicarHorario(page, e.joao.id, "10:00");
  const novo = page.getByRole("dialog", { name: "Novo agendamento" });
  await novo.getByRole("button", { name: /Maria Cliente/ }).click();
  await expect(novo.getByRole("button", { name: "10:00 com João Barbeiro" })).toHaveAttribute("aria-pressed", "true");
  await novo.getByRole("button", { name: "Marcar" }).click();
  await expect(page.getByText("Marcado: Maria Cliente, 10:00 com João Barbeiro.")).toBeVisible();
  await expect(cartao(page, "10:00")).toBeVisible();

  // Outra pessoa marca o mesmo horário enquanto o formulário está aberto: 409 e os horários se atualizam.
  await page.getByRole("button", { name: "Novo agendamento" }).click();
  await novo.getByRole("button", { name: /Maria Cliente/ }).click();
  await novo.getByLabel("Profissional").selectOption({ label: "João Barbeiro" });
  await novo.getByRole("button", { name: "10:45 com João Barbeiro" }).click();
  await e.api("POST", "/api/agendamentos", {
    clienteId: e.cliente.id, profissionalId: e.joao.id, servicoId: e.servico.id, inicio: `${dia}T10:45`, observacoes: null, encaixe: false,
  });
  await novo.getByRole("button", { name: "Marcar" }).click();
  await expect(novo.getByRole("alert")).toHaveText("Este horário já está ocupado.");
  await expect(novo.getByRole("button", { name: "10:45 com João Barbeiro" })).toBeHidden();
  await novo.getByRole("button", { name: "Cancelar" }).click();
  await expect(cartao(page, "10:45")).toBeVisible(); // a grade também atualizou

  // Remarcar para outro horário livre.
  await cartao(page, "10:00").click();
  const detalhe = page.getByRole("dialog", { name: "Maria Cliente · Corte" });
  await detalhe.getByRole("button", { name: "Remarcar" }).click();
  await detalhe.getByRole("button", { name: "11:30 com João Barbeiro" }).click();
  await detalhe.getByRole("button", { name: "Remarcar" }).click();
  await expect(page.getByText("Agendamento remarcado.")).toBeVisible();
  await expect(cartao(page, "11:30")).toBeVisible();
  await expect(cartao(page, "10:00")).toBeHidden();

  // Cancelar libera o horário; com "Cancelados" marcado ele volta a aparecer, riscado.
  await cartao(page, "11:30").click();
  await detalhe.getByRole("button", { name: "Cancelar agendamento" }).click();
  await detalhe.getByLabel("Motivo").fill("Cliente pediu");
  await detalhe.getByRole("button", { name: "Cancelar agendamento" }).click();
  await expect(page.getByText("Agendamento cancelado. O horário ficou livre.")).toBeVisible();
  await expect(cartao(page, "11:30")).toBeHidden();
  await page.getByLabel("Cancelados").click(); // segue o endereço: marca logo depois da navegação
  await expect(page.getByLabel("Cancelados")).toBeChecked();
  await expect(page.getByRole("button", { name: /^11:30 Maria Cliente, Corte com João Barbeiro \(Cancelado\)/ })).toBeVisible();
});

test("bloqueio avisa quem ficou por cima e some ao excluir; dia, semana e mês ficam no endereço", async ({ page }) => {
  test.setTimeout(90_000);
  const e = await empresaComAgenda(page.request);
  const dia = diaFuturo();
  await e.api("POST", "/api/agendamentos", {
    clienteId: e.cliente.id, profissionalId: e.joao.id, servicoId: e.servico.id, inicio: `${dia}T14:00`, observacoes: null, encaixe: false,
  });
  await page.goto(`/painel/agenda?visao=dia&data=${dia}`);
  await expect(cartao(page, "14:00")).toBeVisible();

  await page.getByRole("button", { name: "Bloquear horário" }).click();
  const bloqueio = page.getByRole("dialog", { name: "Bloquear horário" });
  await bloqueio.getByLabel("Agenda").selectOption({ label: "João Barbeiro" });
  await bloqueio.getByLabel("Hora de início").fill("13:00");
  await bloqueio.getByLabel("Hora do fim").fill("15:00");
  await bloqueio.getByLabel("Motivo").fill("Médico");
  await bloqueio.getByRole("button", { name: "Bloquear" }).click();
  await expect(bloqueio.getByRole("status")).toContainText("Um agendamento continua marcado");
  await expect(bloqueio.getByRole("list", { name: "Agendamentos no período bloqueado" })).toContainText("Maria Cliente");
  await bloqueio.getByRole("button", { name: "Entendi" }).click();

  const faixa = page.getByRole("button", { name: "Bloqueado · Médico" });
  await expect(faixa).toBeVisible();
  await expect(cartao(page, "14:00")).toBeVisible(); // nada é cancelado sozinho
  await faixa.click();
  await page.getByRole("dialog", { name: "Excluir bloqueio?" }).getByRole("button", { name: "Excluir bloqueio" }).click();
  await expect(page.getByText("Bloqueio excluído.")).toBeVisible();
  await expect(faixa).toBeHidden();

  // Visões: o endereço guarda a escolha, e voltar no navegador volta para a visão anterior.
  await page.getByRole("button", { name: "Semana", exact: true }).click();
  await expect(page).toHaveURL(/visao=semana/);
  await expect(cartao(page, "14:00")).toBeVisible();
  await page.getByRole("button", { name: "Mês", exact: true }).click();
  await expect(page).toHaveURL(/visao=mes/);
  await page.getByRole("button", { name: new RegExp(`, ${Number(dia.slice(8))} de .*: 1 agendamento$`) }).click();
  await expect(page).toHaveURL(new RegExp(`visao=dia&data=${dia}|data=${dia}.*visao=dia`));
  await expect(cartao(page, "14:00")).toBeVisible();
  await page.goBack();
  await expect(page.getByRole("button", { name: "Mês", exact: true })).toHaveAttribute("aria-pressed", "true");
});
