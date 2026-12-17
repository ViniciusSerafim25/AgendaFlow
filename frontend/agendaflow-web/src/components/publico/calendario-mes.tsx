"use client";

import { dataPorExtenso, diasDoMes, somarMeses, tituloDoPeriodo, type Data } from "@/lib/agenda";
import { NOMES_DIAS, ORDEM_DIAS } from "@/lib/formatos";

/**
 * Calendário de um mês para escolher o dia. Só os dias com horário livre ficam clicáveis;
 * a navegação não passa da janela de agendamento da empresa.
 */
export function CalendarioMes({ mes, primeiro, ultimo, livres, escolhido, aoMudarMes, aoEscolher }: {
  /** Qualquer dia do mês mostrado. */
  mes: Data;
  primeiro: Data;
  ultimo: Data;
  /** null enquanto carrega. */
  livres: Set<string> | null;
  escolhido: Data | null;
  aoMudarMes: (mes: Data) => void;
  aoEscolher: (dia: Data) => void;
}) {
  const doMes = mes.slice(0, 7);
  const anterior = somarMeses(`${doMes}-01`, -1);
  const proximo = somarMeses(`${doMes}-01`, 1);
  const podeVoltar = anterior.slice(0, 7) >= primeiro.slice(0, 7);
  const podeAvancar = proximo.slice(0, 7) <= ultimo.slice(0, 7);

  return (
    <div className="rounded-xl border border-stone-200 bg-white p-3">
      <div className="mb-2 flex items-center justify-between">
        <button type="button" onClick={() => aoMudarMes(anterior)} disabled={!podeVoltar} aria-label="Mês anterior"
          className="rounded-lg px-3 py-1.5 text-lg text-stone-700 hover:bg-stone-100 disabled:invisible">‹</button>
        <p className="font-medium text-stone-900 first-letter:uppercase" aria-live="polite">{tituloDoPeriodo("mes", mes)}</p>
        <button type="button" onClick={() => aoMudarMes(proximo)} disabled={!podeAvancar} aria-label="Próximo mês"
          className="rounded-lg px-3 py-1.5 text-lg text-stone-700 hover:bg-stone-100 disabled:invisible">›</button>
      </div>
      <div className="grid grid-cols-7 gap-1 text-center" aria-busy={livres === null || undefined}>
        {ORDEM_DIAS.map((d) => (
          <span key={d} className="py-1 text-xs font-medium uppercase text-stone-500" aria-hidden="true">{NOMES_DIAS[d].slice(0, 3)}</span>
        ))}
        {diasDoMes(mes).map((dia) => {
          if (!dia.startsWith(doMes)) return <span key={dia} />;
          const livre = !!livres?.has(dia) && dia >= primeiro && dia <= ultimo;
          const marcado = dia === escolhido;
          return (
            <button
              key={dia}
              type="button"
              disabled={!livre}
              aria-pressed={marcado}
              aria-label={`${dataPorExtenso(dia)}${livre ? "" : ", sem horários"}`}
              onClick={() => aoEscolher(dia)}
              className={`aspect-square rounded-lg text-sm tabular-nums transition-colors ${
                marcado
                  ? "bg-marca-700 font-semibold text-white"
                  : livre
                    ? "bg-marca-50 font-medium text-marca-900 hover:bg-marca-100"
                    : "text-stone-300"
              }`}
            >
              {Number(dia.slice(8))}
            </button>
          );
        })}
      </div>
    </div>
  );
}
