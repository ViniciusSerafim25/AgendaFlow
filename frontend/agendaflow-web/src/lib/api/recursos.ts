"use client";

/** Consultas e alterações dos cadastros. Depois de salvar, as listas afetadas são recarregadas. */
import { keepPreviousData, useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { api } from "./cliente";
import type {
  Cliente, ClienteRequest, FaixaHorario, Pagina, ProfissionalDetalhe, ProfissionalRequest,
  Servico, ServicoRequest, Agendamento, Bloqueio, BloqueioCriado, BloqueioRequest, Disponibilidade, MarcarRequest,
  RemarcarRequest, Pendentes, ResumoDoMes, HistoricoDoCliente, Configuracoes, ConfiguracoesRequest, MembroDaEquipe,
  ConviteCriado, Papel,
} from "./tipos";

export const chaves = {
  clientes: ["clientes"] as const,
  servicos: ["servicos"] as const,
  profissionais: ["profissionais"] as const,
  /** Agendamentos, bloqueios e disponibilidade: qualquer alteração na agenda recarrega os três. */
  agenda: ["agenda"] as const,
  configuracoes: ["configuracoes"] as const,
  equipe: ["equipe"] as const,
};

// ---------------- Clientes ----------------

export function useClientes(busca: string, pagina: number, tamanho = 20) {
  const parametros = new URLSearchParams({ pagina: String(pagina), tamanho: String(tamanho) });
  if (busca.trim()) parametros.set("busca", busca.trim());
  return useQuery({
    queryKey: [...chaves.clientes, { busca: busca.trim(), pagina, tamanho }],
    queryFn: ({ signal }) => api<Pagina<Cliente>>(`/api/clientes?${parametros}`, { sinal: signal }),
    placeholderData: keepPreviousData, // a tabela não "pisca" ao trocar de página ou digitar
  });
}

export function useSalvarCliente() {
  const consultas = useQueryClient();
  return useMutation({
    mutationFn: ({ id, dados }: { id?: string; dados: ClienteRequest }) =>
      id
        ? api<Cliente>(`/api/clientes/${id}`, { method: "PUT", corpo: dados })
        : api<Cliente>("/api/clientes", { method: "POST", corpo: dados }),
    onSuccess: () => consultas.invalidateQueries({ queryKey: chaves.clientes }),
  });
}

export function useExcluirCliente() {
  const consultas = useQueryClient();
  return useMutation({
    mutationFn: (id: string) => api<void>(`/api/clientes/${id}`, { method: "DELETE" }),
    onSuccess: () => consultas.invalidateQueries({ queryKey: chaves.clientes }),
  });
}

export const obterCliente = (id: string) => api<Cliente>(`/api/clientes/${id}`);

// ---------------- Serviços ----------------

export function useServicos() {
  return useQuery({
    queryKey: chaves.servicos,
    queryFn: ({ signal }) => api<Servico[]>("/api/servicos", { sinal: signal }),
  });
}

export function useSalvarServico() {
  const consultas = useQueryClient();
  return useMutation({
    mutationFn: ({ id, dados }: { id?: string; dados: ServicoRequest }) =>
      id
        ? api<Servico>(`/api/servicos/${id}`, { method: "PUT", corpo: dados })
        : api<Servico>("/api/servicos", { method: "POST", corpo: dados }),
    onSuccess: () => consultas.invalidateQueries({ queryKey: chaves.servicos }),
  });
}

export function useAtivarServico() {
  const consultas = useQueryClient();
  return useMutation({
    mutationFn: ({ id, ativo }: { id: string; ativo: boolean }) =>
      api<void>(`/api/servicos/${id}/${ativo ? "ativar" : "desativar"}`, { method: "POST" }),
    onSuccess: () => consultas.invalidateQueries({ queryKey: chaves.servicos }),
  });
}

// ---------------- Profissionais ----------------

export function useProfissionais() {
  return useQuery({
    queryKey: chaves.profissionais,
    queryFn: ({ signal }) => api<ProfissionalDetalhe[]>("/api/profissionais", { sinal: signal }),
  });
}

export function useProfissional(id: string) {
  return useQuery({
    queryKey: [...chaves.profissionais, id],
    queryFn: ({ signal }) => api<ProfissionalDetalhe>(`/api/profissionais/${id}`, { sinal: signal }),
  });
}

/** Cada alteração devolve o profissional completo: atualiza o detalhe na hora e recarrega a lista. */
function useAlterarProfissional<V>(executar: (v: V) => Promise<ProfissionalDetalhe>) {
  const consultas = useQueryClient();
  return useMutation({
    mutationFn: executar,
    onSuccess: (profissional) => {
      consultas.setQueryData([...chaves.profissionais, profissional.id], profissional);
      return consultas.invalidateQueries({ queryKey: chaves.profissionais, exact: true });
    },
  });
}

export const useSalvarProfissional = () =>
  useAlterarProfissional(({ id, dados }: { id?: string; dados: ProfissionalRequest }) =>
    id
      ? api<ProfissionalDetalhe>(`/api/profissionais/${id}`, { method: "PUT", corpo: dados })
      : api<ProfissionalDetalhe>("/api/profissionais", { method: "POST", corpo: dados }));

export const useDefinirServicos = (id: string) =>
  useAlterarProfissional((servicoIds: string[]) =>
    api<ProfissionalDetalhe>(`/api/profissionais/${id}/servicos`, { method: "PUT", corpo: { servicoIds } }));

export const useDefinirHorarios = (id: string) =>
  useAlterarProfissional((faixas: FaixaHorario[]) =>
    api<ProfissionalDetalhe>(`/api/profissionais/${id}/horarios`, { method: "PUT", corpo: { faixas } }));

export function useAtivarProfissional() {
  const consultas = useQueryClient();
  return useMutation({
    mutationFn: ({ id, ativo }: { id: string; ativo: boolean }) =>
      api<void>(`/api/profissionais/${id}/${ativo ? "ativar" : "desativar"}`, { method: "POST" }),
    onSuccess: () => consultas.invalidateQueries({ queryKey: chaves.profissionais }),
  });
}

// ---------------- Agenda ----------------

/** A recepção vê o que outra pessoa marcou sem recarregar: atualiza a cada minuto e ao voltar para a janela. */
const ATUALIZAR_AGENDA_MS = 60_000;

export function useAgendamentos(de: string, ate: string) {
  return useQuery({
    queryKey: [...chaves.agenda, "agendamentos", { de, ate }],
    queryFn: ({ signal }) => api<Agendamento[]>(`/api/agendamentos?de=${de}&ate=${ate}`, { sinal: signal }),
    placeholderData: keepPreviousData, // trocar de semana não "pisca" a grade
    refetchInterval: ATUALIZAR_AGENDA_MS,
  });
}

export function useBloqueios(de: string, ate: string) {
  return useQuery({
    queryKey: [...chaves.agenda, "bloqueios", { de, ate }],
    queryFn: ({ signal }) => api<Bloqueio[]>(`/api/bloqueios?de=${de}&ate=${ate}`, { sinal: signal }),
    placeholderData: keepPreviousData,
    refetchInterval: ATUALIZAR_AGENDA_MS,
  });
}

/** Horários livres do serviço no dia. Só consulta com serviço e data escolhidos. */
export function useDisponibilidade(servicoId: string | null, data: string | null) {
  return useQuery({
    queryKey: [...chaves.agenda, "disponibilidade", { servicoId, data }],
    queryFn: ({ signal }) =>
      api<Disponibilidade>(`/api/disponibilidade?servicoId=${servicoId}&data=${data}`, { sinal: signal }),
    enabled: !!servicoId && !!data,
  });
}

function useAlterarAgenda<V, R>(executar: (v: V) => Promise<R>) {
  const consultas = useQueryClient();
  return useMutation({
    mutationFn: executar,
    // Também depois de erro: um 409 quer dizer que a tela estava desatualizada.
    onSettled: () => consultas.invalidateQueries({ queryKey: chaves.agenda }),
  });
}

export const useMarcar = () =>
  useAlterarAgenda((dados: MarcarRequest) => api<Agendamento>("/api/agendamentos", { method: "POST", corpo: dados }));

export const useRemarcar = () =>
  useAlterarAgenda(({ id, dados }: { id: string; dados: RemarcarRequest }) =>
    api<Agendamento>(`/api/agendamentos/${id}/horario`, { method: "PUT", corpo: dados }));

export type AcaoAgendamento = "confirmar" | "concluir" | "falta" | "cancelar";

export const useMudarAgendamento = () =>
  useAlterarAgenda(({ id, acao, versao, motivo }: { id: string; acao: AcaoAgendamento; versao: string; motivo?: string | null }) =>
    api<Agendamento>(`/api/agendamentos/${id}/${acao}`, {
      method: "POST",
      corpo: acao === "cancelar" ? { versao, motivo: motivo ?? null } : { versao },
    }));

export const useCriarBloqueio = () =>
  useAlterarAgenda((dados: BloqueioRequest) => api<BloqueioCriado>("/api/bloqueios", { method: "POST", corpo: dados }));

export const useExcluirBloqueio = () =>
  useAlterarAgenda((id: string) => api<void>(`/api/bloqueios/${id}`, { method: "DELETE" }));

// ---------------- Início (dashboard) ----------------

/** Pedidos esperando confirmação. Faz parte da agenda: confirmar um recarrega também esta lista. */
export function usePendentes() {
  return useQuery({
    queryKey: [...chaves.agenda, "pendentes"],
    queryFn: ({ signal }) => api<Pendentes>("/api/agendamentos/pendentes?limite=10", { sinal: signal }),
    refetchInterval: ATUALIZAR_AGENDA_MS,
  });
}

/** Números do mês ("aaaa-mm"). Só o dono: a API recusa a recepção. */
export function useResumoDoMes(mes: string, habilitado = true) {
  return useQuery({
    queryKey: [...chaves.agenda, "resumo", mes],
    queryFn: ({ signal }) => api<ResumoDoMes>(`/api/dashboard/mes?mes=${mes}`, { sinal: signal }),
    placeholderData: keepPreviousData,
    enabled: habilitado,
  });
}

export function useHistoricoDoCliente(id: string | null, pagina: number) {
  return useQuery({
    queryKey: [...chaves.agenda, "historico", id, pagina],
    queryFn: ({ signal }) =>
      api<HistoricoDoCliente>(`/api/clientes/${id}/agendamentos?pagina=${pagina}&tamanho=10`, { sinal: signal }),
    enabled: !!id,
    placeholderData: keepPreviousData,
  });
}

// ---------------- Configurações e equipe (só o dono) ----------------

export function useConfiguracoes() {
  return useQuery({
    queryKey: chaves.configuracoes,
    queryFn: ({ signal }) => api<Configuracoes>("/api/empresa", { sinal: signal }),
  });
}

export function useSalvarConfiguracoes() {
  const consultas = useQueryClient();
  return useMutation({
    mutationFn: (dados: ConfiguracoesRequest) => api<Configuracoes>("/api/empresa", { method: "PUT", corpo: dados }),
    onSuccess: (salvas) => consultas.setQueryData(chaves.configuracoes, salvas),
  });
}

export function useEquipe() {
  return useQuery({
    queryKey: chaves.equipe,
    queryFn: ({ signal }) => api<MembroDaEquipe[]>("/api/equipe", { sinal: signal }),
  });
}

function useAlterarEquipe<V, R>(executar: (v: V) => Promise<R>) {
  const consultas = useQueryClient();
  return useMutation({
    mutationFn: executar,
    onSettled: () => consultas.invalidateQueries({ queryKey: chaves.equipe }),
  });
}

export const useConvidar = () =>
  useAlterarEquipe((dados: { nome: string; email: string; papel: Papel }) =>
    api<ConviteCriado>("/api/equipe", { method: "POST", corpo: dados }));

export const useNovoConvite = () =>
  useAlterarEquipe((id: string) => api<ConviteCriado>(`/api/equipe/${id}/convite`, { method: "POST" }));

export const useAtivarMembro = () =>
  useAlterarEquipe(({ id, ativo }: { id: string; ativo: boolean }) =>
    api<MembroDaEquipe>(`/api/equipe/${id}/${ativo ? "reativar" : "desativar"}`, { method: "POST" }));

export const useTrocarSenha = () =>
  useMutation({
    mutationFn: (dados: { senhaAtual: string; novaSenha: string }) =>
      api<void>("/api/auth/senha", { method: "POST", corpo: dados }),
  });
