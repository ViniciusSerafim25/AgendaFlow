import { expect, type APIRequestContext, type Page } from "@playwright/test";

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

/** Um dia daqui a uma semana, "2026-12-24" (a grade cobre todos os dias, então o dia da semana não importa). */
export const diaFuturo = (dias = 7) => new Date(Date.now() + dias * 86_400_000).toISOString().slice(0, 10);

/**
 * Empresa pronta para a agenda, criada direto pela API (o cadastro pela tela tem o próprio teste):
 * um serviço de 30 min + 10 de intervalo, dois profissionais com grade 08–12 e 13–18 todos os dias e uma cliente.
 * Com page.request, o cookie de renovação fica no navegador do teste e o painel abre logado; com o `request`
 * do teste (contexto separado), o navegador continua sem login, como um cliente na página pública.
 */
export async function empresaComAgenda(requisicoes: APIRequestContext) {
  const dados = dadosNovos();
  const cadastro = await requisicoes.post("/api/auth/cadastro", {
    data: { nomeEmpresa: dados.empresa, slug: null, nome: "Zé Teste", email: dados.email, senha: SENHA },
  });
  expect(cadastro.ok(), await cadastro.text()).toBeTruthy();
  const sessao = await cadastro.json();
  const token: string = sessao.tokenAcesso;
  const slug: string = sessao.usuario.empresa.slug;

  async function api<T = { id: string }>(method: string, url: string, data?: unknown): Promise<T> {
    const r = await requisicoes.fetch(url, { method, data, headers: { Authorization: `Bearer ${token}` } });
    expect(r.ok(), `${method} ${url}: ${r.status()} ${await r.text()}`).toBeTruthy();
    return (r.status() === 204 ? null : await r.json()) as T;
  }

  const servico = await api("POST", "/api/servicos", {
    nome: "Corte", descricao: null, duracaoMinutos: 30, intervaloAposMinutos: 10, preco: 50,
  });
  const faixas = [0, 1, 2, 3, 4, 5, 6].flatMap((diaSemana) => [
    { diaSemana, inicio: "08:00", fim: "12:00" },
    { diaSemana, inicio: "13:00", fim: "18:00" },
  ]);
  const profissional = async (nome: string) => {
    const p = await api("POST", "/api/profissionais", { nome, email: null, telefone: null });
    await api("PUT", `/api/profissionais/${p.id}/servicos`, { servicoIds: [servico.id] });
    await api("PUT", `/api/profissionais/${p.id}/horarios`, { faixas });
    return p;
  };
  const ana = await profissional("Ana Souza");
  const joao = await profissional("João Barbeiro");
  const cliente = await api("POST", "/api/clientes", { nome: "Maria Cliente", telefone: "11988887777", email: null, observacoes: null });

  return { ...dados, slug, api, servico, ana, joao, cliente };
}
