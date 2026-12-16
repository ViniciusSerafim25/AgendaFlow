"use client";

/** Consultas e alterações dos cadastros. Depois de salvar, as listas afetadas são recarregadas. */
import { keepPreviousData, useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { api } from "./cliente";
import type {
  Cliente, ClienteRequest, FaixaHorario, Pagina, ProfissionalDetalhe, ProfissionalRequest,
  ProfissionalResumo, Servico, ServicoRequest,
} from "./tipos";

export const chaves = {
  clientes: ["clientes"] as const,
  servicos: ["servicos"] as const,
  profissionais: ["profissionais"] as const,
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
    queryFn: ({ signal }) => api<ProfissionalResumo[]>("/api/profissionais", { sinal: signal }),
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
