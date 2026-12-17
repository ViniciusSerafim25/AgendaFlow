"use client";

import { useDisponibilidade } from "@/lib/api/recursos";
import { mensagemDoErro } from "@/lib/api/cliente";
import { Girando } from "@/components/ui/botao";

export interface Escolha { profissionalId: string; hora: string }

/**
 * Horários livres (da API) agrupados por profissional. Sem profissional escolhido, mostra todos que fazem o
 * serviço: clicar num horário escolhe os dois.
 */
export function SeletorHorario({ servicoId, data, profissionalId, escolha, aoEscolher }: {
  servicoId: string;
  data: string;
  /** "" = qualquer profissional. */
  profissionalId: string;
  escolha: Escolha | null;
  aoEscolher: (e: Escolha) => void;
}) {
  const consulta = useDisponibilidade(servicoId || null, data || null);

  if (!servicoId || !data) return <p className="text-sm text-stone-500">Escolha o serviço e a data para ver os horários.</p>;
  if (consulta.isPending) return <p className="flex items-center gap-2 text-sm text-stone-500"><Girando /> Procurando horários livres…</p>;
  if (consulta.isError) return <p role="alert" className="text-sm text-red-700">{mensagemDoErro(consulta.error)}</p>;

  const grupos = consulta.data.profissionais.filter((p) => !profissionalId || p.profissionalId === profissionalId);
  if (grupos.length === 0) return <p className="text-sm text-stone-600">Nenhum profissional ativo faz este serviço.</p>;

  return (
    <div className="max-h-64 space-y-3 overflow-y-auto pr-1">
      {grupos.map((g) => (
        <fieldset key={g.profissionalId}>
          <legend className="mb-1.5 text-sm font-medium text-stone-700">{g.profissionalNome}</legend>
          {g.horarios.length === 0 ? (
            <p className="text-sm text-stone-500">Sem horário livre neste dia.</p>
          ) : (
            <div className="flex flex-wrap gap-1.5">
              {g.horarios.map((h) => {
                const escolhido = escolha?.profissionalId === g.profissionalId && escolha.hora === h;
                return (
                  <button
                    key={h}
                    type="button"
                    aria-pressed={escolhido}
                    aria-label={`${h} com ${g.profissionalNome}`}
                    onClick={() => aoEscolher({ profissionalId: g.profissionalId, hora: h })}
                    className={`rounded-md border px-2.5 py-1 text-sm tabular-nums ${
                      escolhido ? "border-marca-700 bg-marca-700 text-white" : "border-stone-300 bg-white text-stone-800 hover:border-marca-600 hover:bg-marca-50"
                    }`}
                  >
                    {h}
                  </button>
                );
              })}
            </div>
          )}
        </fieldset>
      ))}
    </div>
  );
}

/** O horário escolhido ainda está na lista de livres (depois de recarregar, outra pessoa pode ter marcado). */
export function useHorarioLivre(servicoId: string, data: string, escolha: Escolha | null): boolean {
  const consulta = useDisponibilidade(servicoId || null, data || null);
  if (!escolha || !consulta.data) return false;
  return consulta.data.profissionais.some((p) => p.profissionalId === escolha.profissionalId && p.horarios.includes(escolha.hora));
}
