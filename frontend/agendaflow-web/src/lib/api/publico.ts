"use client";

/** Página pública de agendamento (sem login). A empresa vem do endereço: /api/publico/{slug}. */
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { api } from "./cliente";
import type { AgendamentoPublico, MarcacaoPublica, PedidoPublico } from "./tipos";

const base = (slug: string) => `/api/publico/${encodeURIComponent(slug)}`;
const chave = (slug: string) => ["publico", slug] as const;

/** Dias do período com algum horário livre. profissionalId vazio = qualquer um. */
export function useDiasLivres(slug: string, servicoId: string, de: string, ate: string, profissionalId: string) {
  const p = new URLSearchParams({ servicoId, de, ate });
  if (profissionalId) p.set("profissionalId", profissionalId);
  return useQuery({
    queryKey: [...chave(slug), "dias", { servicoId, de, ate, profissionalId }],
    queryFn: ({ signal }) => api<{ dias: string[] }>(`${base(slug)}/dias?${p}`, { sinal: signal }),
    enabled: !!servicoId && de <= ate,
    staleTime: 15_000,
  });
}

export function useHorariosPublicos(slug: string, servicoId: string, data: string | null, profissionalId: string) {
  const p = new URLSearchParams({ servicoId, data: data ?? "" });
  if (profissionalId) p.set("profissionalId", profissionalId);
  return useQuery({
    queryKey: [...chave(slug), "horarios", { servicoId, data, profissionalId }],
    queryFn: ({ signal }) => api<{ horarios: string[] }>(`${base(slug)}/horarios?${p}`, { sinal: signal }),
    enabled: !!servicoId && !!data,
    staleTime: 15_000,
  });
}

export function useMarcarPublico(slug: string) {
  const consultas = useQueryClient();
  return useMutation({
    mutationFn: (pedido: PedidoPublico) => api<MarcacaoPublica>(`${base(slug)}/agendamentos`, { method: "POST", corpo: pedido }),
    // Também depois de erro: um 409 quer dizer que alguém marcou antes, e os horários mudaram.
    onSettled: () => consultas.invalidateQueries({ queryKey: chave(slug) }),
  });
}

export function useAgendamentoPublico(slug: string, codigo: string) {
  return useQuery({
    queryKey: [...chave(slug), "agendamento", codigo],
    queryFn: ({ signal }) => api<AgendamentoPublico>(`${base(slug)}/agendamentos/${encodeURIComponent(codigo)}`, { sinal: signal }),
  });
}

export function useCancelarPublico(slug: string, codigo: string) {
  const consultas = useQueryClient();
  return useMutation({
    mutationFn: () => api<AgendamentoPublico>(`${base(slug)}/agendamentos/${encodeURIComponent(codigo)}/cancelar`, { method: "POST" }),
    onSuccess: (agendamento) => {
      consultas.setQueryData([...chave(slug), "agendamento", codigo], agendamento);
      return consultas.invalidateQueries({ queryKey: chave(slug) });
    },
  });
}
