"use client";

import { useLayoutEffect, useRef, type ReactNode } from "react";
import { dataDe, distribuirEmColunas, horaDe, horasVisiveis, minutosDe, type Data } from "@/lib/agenda";
import type { Agendamento, Bloqueio } from "@/lib/api/tipos";
import { COR_STATUS, ROTULO_STATUS } from "./status";

/** Uma coluna da grade: um profissional (visão dia) ou um dia (visão semana). */
export interface ColunaGrade {
  chave: string;
  titulo: ReactNode;
  data: Data;
  /** Quem atende nesta coluna (para já preencher o novo agendamento). */
  profissionalId: string | null;
  /** Faixas de trabalho em minutos; o resto fica sombreado. */
  expediente: { inicio: number; fim: number }[];
  agendamentos: Agendamento[];
  bloqueios: Bloqueio[];
  destaque?: boolean;
}

const PX_POR_MINUTO = 1.2; // 1 h = 72 px; 15 min = 18 px
const ALTURA_MINIMA = 22;

/** Pedaço de [inicio, fim] (textos locais) que cai no dia, em minutos. Agendamentos e bloqueios podem atravessar a meia-noite. */
function noDia(inicio: string, fim: string, dia: Data): { inicio: number; fim: number } | null {
  if (dataDe(inicio) > dia || dataDe(fim) < dia) return null;
  const i = dataDe(inicio) < dia ? 0 : minutosDe(inicio);
  const f = dataDe(fim) > dia ? 24 * 60 : minutosDe(fim);
  return f > i ? { inicio: i, fim: f } : null;
}

export function GradeHoras({ colunas, agora, larguraMinima, aoClicarHorario, aoAbrirAgendamento, aoAbrirBloqueio }: {
  colunas: ColunaGrade[];
  agora: { data: Data; minutos: number };
  larguraMinima: number;
  aoClicarHorario: (coluna: ColunaGrade, minutos: number) => void;
  aoAbrirAgendamento: (a: Agendamento) => void;
  aoAbrirBloqueio: (b: Bloqueio) => void;
}) {
  // Horas visíveis: grade de todos + o que estiver fora dela (encaixes).
  const faixas = colunas.flatMap((c) => [
    ...c.expediente,
    ...c.agendamentos.map((a) => noDia(a.inicio, a.ocupadoAte, c.data)).filter((x) => x !== null),
  ]);
  const horas = horasVisiveis(faixas);
  const altura = (horas.fim - horas.inicio) * PX_POR_MINUTO;
  const y = (minutos: number) => (Math.min(Math.max(minutos, horas.inicio), horas.fim) - horas.inicio) * PX_POR_MINUTO;

  // Ao abrir, rola até a hora atual (ou o começo do expediente).
  const rolagem = useRef<HTMLDivElement>(null);
  const temHoje = colunas.some((c) => c.data === agora.data);
  const periodo = colunas.map((c) => c.chave).join();
  useLayoutEffect(() => {
    const alvo = temHoje ? agora.minutos - 60 : horas.inicio;
    rolagem.current?.scrollTo({ top: Math.max(0, y(alvo)) });
    // Só quando muda o período mostrado, não a cada minuto.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [periodo, horas.inicio]);

  const linhasDasHoras = Array.from({ length: (horas.fim - horas.inicio) / 60 }, (_, i) => horas.inicio + i * 60);

  return (
    <div ref={rolagem} className="max-h-[calc(100dvh-15rem)] min-h-96 overflow-auto">
      <div style={{ minWidth: 56 + colunas.length * larguraMinima }}>
        {/* Cabeçalho fixo ao rolar */}
        <div className="sticky top-0 z-20 flex border-b border-stone-200 bg-superficie">
          <div className="w-14 shrink-0" />
          {colunas.map((c) => (
            <div key={c.chave} className={`min-w-0 flex-1 border-l border-stone-200 px-2 py-2 text-center text-sm ${c.destaque ? "bg-marca-50" : ""}`}>
              {c.titulo}
            </div>
          ))}
        </div>

        <div className="flex">
          <div className="relative w-14 shrink-0" style={{ height: altura }} aria-hidden="true">
            {linhasDasHoras.map((m) => (
              <span key={m} className="absolute right-2 -translate-y-1/2 text-xs text-stone-500 first:translate-y-0" style={{ top: y(m) }}>
                {horaDe(m)}
              </span>
            ))}
          </div>

          {colunas.map((c) => (
            <Coluna
              key={c.chave}
              coluna={c}
              altura={altura}
              y={y}
              horas={horas}
              agora={c.data === agora.data && agora.minutos >= horas.inicio && agora.minutos <= horas.fim ? agora.minutos : null}
              aoClicarHorario={aoClicarHorario}
              aoAbrirAgendamento={aoAbrirAgendamento}
              aoAbrirBloqueio={aoAbrirBloqueio}
            />
          ))}
        </div>
      </div>
    </div>
  );
}

function Coluna({ coluna, altura, y, horas, agora, aoClicarHorario, aoAbrirAgendamento, aoAbrirBloqueio }: {
  coluna: ColunaGrade;
  altura: number;
  y: (minutos: number) => number;
  horas: { inicio: number; fim: number };
  agora: number | null;
  aoClicarHorario: (coluna: ColunaGrade, minutos: number) => void;
  aoAbrirAgendamento: (a: Agendamento) => void;
  aoAbrirBloqueio: (b: Bloqueio) => void;
}) {
  const itens = coluna.agendamentos
    .map((a) => ({ a, faixa: noDia(a.inicio, a.ocupadoAte, coluna.data), atendimento: noDia(a.inicio, a.fim, coluna.data) }))
    .filter((x): x is typeof x & { faixa: { inicio: number; fim: number } } => x.faixa !== null);
  const posicoes = distribuirEmColunas(itens.map((x) => ({ id: x.a.id, ...x.faixa })));

  function clicar(e: React.MouseEvent<HTMLDivElement>) {
    if (e.target !== e.currentTarget) return; // clique num cartão já foi tratado por ele
    const minutos = horas.inicio + (e.nativeEvent.offsetY / PX_POR_MINUTO);
    aoClicarHorario(coluna, Math.min(Math.floor(minutos / 15) * 15, horas.fim - 15));
  }

  return (
    <div className="relative min-w-0 flex-1 border-l border-stone-200 bg-stone-100" style={{ height: altura }}>
      {/* Expediente em branco sobre o fundo cinza (fora do expediente) */}
      {coluna.expediente.map((f, i) => (
        <div key={i} className="pointer-events-none absolute inset-x-0 bg-superficie" style={{ top: y(f.inicio), height: y(f.fim) - y(f.inicio) }} />
      ))}
      {/* Linhas das horas e meias horas */}
      <div
        className="pointer-events-none absolute inset-0"
        style={{
          backgroundImage: `repeating-linear-gradient(to bottom, var(--color-stone-200) 0 1px, transparent 1px ${30 * PX_POR_MINUTO}px, var(--color-stone-100) ${30 * PX_POR_MINUTO}px calc(${30 * PX_POR_MINUTO}px + 1px), transparent calc(${30 * PX_POR_MINUTO}px + 1px) ${60 * PX_POR_MINUTO}px)`,
        }}
      />

      {/* Área clicável: um clique num espaço vazio abre o novo agendamento naquele horário */}
      <div className="absolute inset-0 cursor-pointer" onClick={clicar} title="Clique para marcar neste horário" data-testid={`coluna-${coluna.chave}`} />

      {coluna.bloqueios.map((b) => {
        const faixa = noDia(b.inicio, b.fim, coluna.data);
        if (!faixa || faixa.fim <= horas.inicio || faixa.inicio >= horas.fim) return null;
        // A faixa hachurada inteira abre o bloqueio com o mouse; o rótulo no topo é o botão de verdade e fica acima
        // dos cartões (um agendamento por cima de um bloqueio não pode esconder o único jeito de abri-lo).
        const topo = y(faixa.inicio);
        return (
          <div key={b.id}>
            <div
              aria-hidden="true"
              onClick={() => aoAbrirBloqueio(b)}
              className="absolute inset-x-0 z-[1] cursor-pointer border-y border-stone-300"
              style={{
                top: topo, height: Math.max(y(faixa.fim) - topo, 12),
                backgroundImage:
                  "repeating-linear-gradient(135deg, color-mix(in srgb, var(--color-stone-500) 14%, transparent) 0 6px, color-mix(in srgb, var(--color-stone-100) 85%, transparent) 6px 12px)",
              }}
            />
            <button
              type="button"
              onClick={() => aoAbrirBloqueio(b)}
              className="absolute right-1 z-[12] max-w-[calc(100%-0.5rem)] truncate rounded bg-stone-100/90 px-1.5 text-left text-[11px] font-medium text-stone-600 ring-1 ring-stone-300 hover:bg-stone-200"
              style={{ top: topo + 2 }}
            >
              Bloqueado{b.motivo ? ` · ${b.motivo}` : ""}
            </button>
          </div>
        );
      })}

      {itens.map(({ a, faixa, atendimento }) => {
        const p = posicoes.get(a.id)!;
        const topo = y(faixa.inicio);
        const fimAtendimento = atendimento ? y(atendimento.fim) : topo;
        const alturaTotal = Math.max(y(faixa.fim) - topo, ALTURA_MINIMA);
        const alturaAtendimento = Math.max(fimAtendimento - topo, ALTURA_MINIMA);
        const compacto = alturaAtendimento < 40;
        return (
          <div
            key={a.id}
            className="absolute z-10 px-0.5"
            style={{ top: topo, height: alturaTotal, left: `${(p.coluna / p.colunas) * 100}%`, width: `${100 / p.colunas}%` }}
          >
            <button
              type="button"
              onClick={() => aoAbrirAgendamento(a)}
              aria-label={`${horaDe(minutosDe(a.inicio))} ${a.clienteNome}, ${a.servicoNome} com ${a.profissionalNome} (${ROTULO_STATUS[a.status]})`}
              className={`block w-full overflow-hidden rounded-md border-l-4 px-1.5 text-left text-xs shadow-sm hover:brightness-95 ${COR_STATUS[a.status]} ${compacto ? "py-0.5" : "py-1"}`}
              style={{ height: alturaAtendimento }}
            >
              <span className="font-semibold">{horaDe(minutosDe(a.inicio))}</span> {a.clienteNome}
              {compacto ? <span className="opacity-75"> · {a.servicoNome}</span> : <span className="block truncate opacity-80">{a.servicoNome}</span>}
            </button>
            {/* Intervalo depois do atendimento: ocupa a agenda, mas não é o atendimento */}
            {alturaTotal > alturaAtendimento && (
              <div className="rounded-b-md bg-stone-300/40" style={{ height: alturaTotal - alturaAtendimento }} title="Intervalo após o atendimento" />
            )}
          </div>
        );
      })}

      {agora !== null && (
        <div className="pointer-events-none absolute inset-x-0 z-[15] border-t-2 border-red-500" style={{ top: y(agora) }} aria-hidden="true">
          <span className="absolute -left-1 -top-1.5 size-2.5 rounded-full bg-red-500" />
        </div>
      )}
    </div>
  );
}
