// No projeto "celular" (o nome do arquivo tem "celular"): o cliente abre o link da empresa pelo telefone.
import { expect, test, type Page } from "@playwright/test";
import { diaFuturo, empresaComAgenda, SENHA } from "./apoio";

const porExtenso = new Intl.DateTimeFormat("pt-BR", { timeZone: "UTC", weekday: "long", day: "numeric", month: "long", year: "numeric" });
const rotuloDoDia = (dia: string) => porExtenso.format(new Date(`${dia}T00:00:00Z`));

/** No calendário da página pública, vai até o mês do dia e clica nele. */
async function escolherDia(page: Page, dia: string) {
  const alvo = dia.slice(0, 7); // "aaaa-mm"
  const titulo = page.locator("p[aria-live]").first();
  for (let i = 0; i < 4; i++) {
    await expect(page.locator("[aria-busy]")).toHaveCount(0); // dias livres carregados
    const texto = (await titulo.textContent()) ?? "";
    const [nomeMes, , ano] = texto.toLowerCase().split(" ");
    const mostrado = `${ano}-${String(MESES.indexOf(nomeMes) + 1).padStart(2, "0")}`;
    if (mostrado === alvo) break;
    await page.getByRole("button", { name: mostrado < alvo ? "Próximo mês" : "Mês anterior" }).click();
  }
  await page.getByRole("button", { name: rotuloDoDia(dia), exact: true }).click();
}

const MESES = ["janeiro", "fevereiro", "março", "abril", "maio", "junho", "julho", "agosto", "setembro", "outubro", "novembro", "dezembro"];

test("cliente marca pelo celular sem login e a recepção confirma no painel", async ({ page, request, browser, baseURL }) => {
  test.setTimeout(90_000);
  const e = await empresaComAgenda(request); // o navegador do cliente continua sem login
  const dia = diaFuturo();

  await page.goto(`/empresa/${e.slug}`);
  await expect(page.getByRole("heading", { name: e.empresa, level: 1 })).toBeVisible();
  // Um serviço só: já vem escolhido; "qualquer profissional" é o padrão.
  await expect(page.getByRole("button", { name: /^Corte/ })).toHaveAttribute("aria-pressed", "true");
  await expect(page.getByRole("button", { name: "Qualquer profissional" })).toHaveAttribute("aria-pressed", "true");

  await escolherDia(page, dia);
  await page.getByRole("group", { name: "Horários livres" }).getByRole("button", { name: "10:00" }).click();
  await page.getByLabel("Seu nome").fill("Paula Cliente");
  await page.getByLabel("Telefone (WhatsApp)").fill("11977776666");
  await page.getByRole("button", { name: "Confirmar agendamento" }).click();

  await expect(page.getByRole("heading", { name: "Pedido recebido" })).toBeVisible();
  await expect(page.getByText("Guarde este link")).toBeVisible();
  await expect(page).toHaveURL(new RegExp(`/empresa/${e.slug}/agendamento/[A-Za-z0-9_-]{24}\\?novo=1$`));
  const link = page.url().replace("?novo=1", "");

  // A recepção, logada no painel, vê o pedido pendente e confirma.
  const painel = await browser.newContext({ baseURL });
  const recepcao = await painel.newPage();
  expect((await painel.request.post("/api/auth/login", { data: { email: e.email, senha: SENHA } })).ok()).toBeTruthy();
  await recepcao.goto(`/painel/agenda?visao=dia&data=${dia}`);
  const pendente = recepcao.getByRole("button", { name: /^10:00 Paula Cliente, Corte com .* \(Pendente\)$/ });
  await pendente.click();
  await recepcao.getByRole("dialog").getByRole("button", { name: "Confirmar" }).click();
  await expect(recepcao.getByText("Agendamento confirmado.")).toBeVisible();
  await painel.close();

  // O cliente abre o link de novo: confirmado.
  await page.goto(link);
  await expect(page.getByRole("heading", { name: "Horário confirmado" })).toBeVisible();
  await expect(page.getByText("Guarde este link")).toBeHidden(); // só logo depois de marcar
});

test("cliente cancela pelo link e o horário volta para a página", async ({ page, request }) => {
  const e = await empresaComAgenda(request);
  const dia = diaFuturo();
  const marcado = await request.post(`/api/publico/${e.slug}/agendamentos`, {
    data: { servicoId: e.servico.id, profissionalId: e.ana.id, inicio: `${dia}T11:00`, nome: "Paula Cliente", telefone: "11977776666", email: null, observacoes: null },
  });
  expect(marcado.ok()).toBeTruthy();
  const { codigo } = await marcado.json();

  await page.goto(`/empresa/${e.slug}/agendamento/${codigo}`);
  await expect(page.getByRole("heading", { name: "Pedido recebido" })).toBeVisible();
  await page.getByRole("button", { name: "Cancelar agendamento" }).click();
  await page.getByRole("button", { name: "Sim, cancelar" }).click();
  await expect(page.getByRole("heading", { name: "Agendamento cancelado" })).toBeVisible();

  await page.getByRole("link", { name: "Marcar outro horário" }).click();
  await page.getByRole("button", { name: "Ana Souza" }).click();
  await escolherDia(page, dia);
  await expect(page.getByRole("group", { name: "Horários livres" }).getByRole("button", { name: "11:00" })).toBeVisible();
});

test("endereço que não existe mostra a página de não encontrado", async ({ page }) => {
  await page.goto("/empresa/essa-empresa-nao-existe");
  await expect(page.getByRole("heading", { name: "Página não encontrada" })).toBeVisible();
});
