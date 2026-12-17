import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { render, screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { beforeEach, describe, expect, it, vi } from "vitest";
import type { ProfissionalDetalhe } from "@/lib/api/tipos";
import { NovoAgendamento } from "./novo-agendamento";

const api = vi.hoisted(() => vi.fn());
vi.mock("@/lib/api/cliente", async (original) => ({ ...(await original<typeof import("@/lib/api/cliente")>()), api }));
const { ErroApi } = await import("@/lib/api/cliente");

const profissional = (id: string, nome: string): ProfissionalDetalhe => ({
  id, nome, email: null, telefone: null, ativo: true, servicoIds: ["corte"], horarios: [],
});
const PROFISSIONAIS = [profissional("ana", "Ana"), profissional("joao", "João")];

/** Respostas da API por rota; POST /api/agendamentos usa `marcar`. */
function responder(marcar: (corpo: unknown) => unknown) {
  api.mockImplementation(async (url: string, opcoes?: { method?: string; corpo?: unknown }) => {
    if (url.startsWith("/api/servicos")) return [{ id: "corte", nome: "Corte", descricao: null, duracaoMinutos: 30, intervaloAposMinutos: 10, preco: 50, ativo: true }];
    if (url.startsWith("/api/clientes")) return { itens: [{ id: "maria", nome: "Maria", telefone: "11988887777", email: null, observacoes: null, criadoEm: "" }], total: 1, numero: 1, tamanho: 6 };
    if (url.startsWith("/api/disponibilidade")) return {
      data: "2026-12-24", servicoId: "corte", duracaoMinutos: 30,
      profissionais: [
        { profissionalId: "ana", profissionalNome: "Ana", horarios: ["09:00", "10:00"] },
        { profissionalId: "joao", profissionalNome: "João", horarios: ["10:00", "10:15"] },
      ],
    };
    if (url === "/api/agendamentos" && opcoes?.method === "POST") return marcar(opcoes.corpo);
    throw new Error(`rota inesperada: ${url}`);
  });
}

function montar(inicio: Parameters<typeof NovoAgendamento>[0]["inicio"]) {
  const aoMarcar = vi.fn();
  const consultas = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  render(
    <QueryClientProvider client={consultas}>
      <NovoAgendamento inicio={inicio} profissionais={PROFISSIONAIS} aoMarcar={aoMarcar} aoCancelar={() => {}} />
    </QueryClientProvider>,
  );
  return aoMarcar;
}

const corpoEnviado = () => api.mock.calls.find(([url, o]) => url === "/api/agendamentos" && o?.method === "POST")?.[1].corpo;

describe("NovoAgendamento", () => {
  beforeEach(() => {
    api.mockReset(); // em bloco: uma função devolvida pelo beforeEach seria chamada como limpeza
  });

  it("o horário clicado na grade já vem escolhido e é enviado em horário local", async () => {
    const usuario = userEvent.setup();
    responder((corpo) => ({ id: "novo", ...(corpo as object) }));
    const aoMarcar = montar({ data: "2026-12-24", minutos: 600, profissionalId: "joao" });

    await usuario.click(await screen.findByRole("button", { name: /Maria/ }));
    expect(await screen.findByRole("button", { name: "10:00 com João" })).toHaveAttribute("aria-pressed", "true");
    expect(screen.queryByRole("button", { name: /com Ana/ })).toBeNull(); // só os horários do profissional da coluna clicada
    await usuario.click(screen.getByRole("button", { name: "Marcar" }));

    await waitFor(() => expect(aoMarcar).toHaveBeenCalled());
    expect(corpoEnviado()).toEqual({
      clienteId: "maria", servicoId: "corte", profissionalId: "joao", inicio: "2026-12-24T10:00", observacoes: null, encaixe: false,
    });
  });

  it("sem profissional, um horário de qualquer um escolhe os dois", async () => {
    const usuario = userEvent.setup();
    responder((corpo) => ({ id: "novo", ...(corpo as object) }));
    montar({ data: "2026-12-24" });

    await usuario.click(await screen.findByRole("button", { name: /Maria/ }));
    await usuario.click(await screen.findByRole("button", { name: "09:00 com Ana" }));
    await usuario.click(screen.getByRole("button", { name: "Marcar" }));
    await waitFor(() => expect(corpoEnviado()).toMatchObject({ profissionalId: "ana", inicio: "2026-12-24T09:00" }));
  });

  it("horário clicado ocupado: avisa; o encaixe envia a hora digitada", async () => {
    const usuario = userEvent.setup();
    responder((corpo) => ({ id: "novo", ...(corpo as object) }));
    montar({ data: "2026-12-24", minutos: 19 * 60, profissionalId: "joao" });

    await usuario.click(await screen.findByRole("button", { name: /Maria/ }));
    expect(await screen.findByText(/19:00 não está livre/)).toBeInTheDocument();
    await usuario.click(screen.getByRole("checkbox", { name: /Encaixe/ }));
    expect(screen.getByLabelText("Hora do encaixe")).toHaveValue("19:00");
    await usuario.click(screen.getByRole("button", { name: "Marcar" }));
    await waitFor(() => expect(corpoEnviado()).toMatchObject({ profissionalId: "joao", inicio: "2026-12-24T19:00", encaixe: true }));
  });

  it("conflito da API aparece no formulário e desfaz a escolha", async () => {
    const usuario = userEvent.setup();
    responder(() => { throw new ErroApi(409, "Conflito", "Este horário já está ocupado."); });
    const aoMarcar = montar({ data: "2026-12-24", minutos: 615, profissionalId: "joao" });

    await usuario.click(await screen.findByRole("button", { name: /Maria/ }));
    await usuario.click(await screen.findByRole("button", { name: "Marcar" }));
    expect(await screen.findByRole("alert")).toHaveTextContent("Este horário já está ocupado.");
    expect(screen.getByRole("button", { name: "10:15 com João" })).toHaveAttribute("aria-pressed", "false");
    expect(aoMarcar).not.toHaveBeenCalled();
  });

  it("pede o cliente antes de enviar", async () => {
    const usuario = userEvent.setup();
    responder(() => ({}));
    montar({ data: "2026-12-24", minutos: 600, profissionalId: "joao" });
    await usuario.click(await screen.findByRole("button", { name: "Marcar" }));
    expect(await screen.findByRole("alert")).toHaveTextContent("Escolha o cliente.");
    expect(corpoEnviado()).toBeUndefined();
  });
});
