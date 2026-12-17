"use client";

import { dataDe, dataPorExtenso, diasDoMes, horaDe, minutosDe, type Data } from "@/lib/agenda";
import type { Agendamento, Bloqueio } from "@/lib/api/tipos";
import { NOMES_DIAS, ORDEM_DIAS } from "@/lib/formatos";

const MOSTRAR_POR_DIA = 3;

/** Grade do mês: quantos agendamentos e os primeiros nomes de cada dia. Clicar num dia abre a visão dia. */
export function VisaoMes({ data, hoje, agendamentos, bloqueios, aoAbrirDia }: {
  data: Data;
  hoje: Data;
  agendamentos: Agendamento[];
  bloqueios: Bloqueio[];
  aoAbrirDia: (dia: Data) => void;
}) {
  const mes = data.slice(0, 7);
  const porDia = Map.groupBy(agendamentos, (a) => dataDe(a.inicio));

  return (
    <div className="overflow-x-auto">
      <div className="grid min-w-[42rem] grid-cols-7">
        {ORDEM_DIAS.map((d) => (
          <div key={d} className="border-b border-stone-200 px-2 py-2 text-center text-xs font-medium uppercase tracking-wide text-stone-500">
            {NOMES_DIAS[d].slice(0, 3)}
          </div>
        ))}
        {diasDoMes(data).map((dia) => {
          const doDia = (porDia.get(dia) ?? []).toSorted((a, b) => a.inicio.localeCompare(b.inicio));
          const bloqueado = bloqueios.some((b) => dataDe(b.inicio) <= dia && dataDe(b.fim) >= dia && !(b.fim === `${dia}T00:00:00`));
          const foraDoMes = !dia.startsWith(mes);
          return (
            <button
              key={dia}
              type="button"
              onClick={() => aoAbrirDia(dia)}
              aria-label={`${dataPorExtenso(dia)}: ${doDia.length} agendamento${doDia.length === 1 ? "" : "s"}${bloqueado ? ", com bloqueio" : ""}`}
              className={`flex min-h-28 flex-col gap-1 border-b border-l border-stone-200 p-1.5 text-left align-top hover:bg-stone-50 [&:nth-child(7n+1)]:border-l-0 ${foraDoMes ? "bg-stone-50/70 text-stone-400" : ""}`}
            >
              <span className="flex items-center justify-between">
                <span className={`inline-flex size-7 items-center justify-center rounded-full text-sm ${dia === hoje ? "bg-marca-700 font-semibold text-white" : ""}`}>
                  {Number(dia.slice(8))}
                </span>
                {bloqueado && <span className="rounded bg-stone-200 px-1.5 text-[11px] font-medium text-stone-600">Bloqueio</span>}
              </span>
              {doDia.slice(0, MOSTRAR_POR_DIA).map((a) => (
                <span key={a.id} className={`truncate rounded px-1 text-xs ${a.status === "Cancelado" ? "text-stone-400 line-through" : "bg-marca-50 text-marca-900"}`}>
                  {horaDe(minutosDe(a.inicio))} {a.clienteNome}
                </span>
              ))}
              {doDia.length > MOSTRAR_POR_DIA && (
                <span className="px-1 text-xs font-medium text-stone-600">+{doDia.length - MOSTRAR_POR_DIA} mais</span>
              )}
            </button>
          );
        })}
      </div>
    </div>
  );
}
