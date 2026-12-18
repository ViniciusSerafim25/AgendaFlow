"use client";

import { useId, useState } from "react";
import type { DiaSemana } from "@/lib/api/tipos";
import { NOMES_DIAS, ORDEM_DIAS } from "@/lib/formatos";
import { copiarParaDiasUteis, horasNaSemana, proximaFaixa, type Faixa, type Grade } from "@/lib/grade";
import { Botao } from "@/components/ui/botao";
import { ErroFormulario } from "@/components/ui/campos";

/**
 * Editor da grade semanal. O almoço é o vão entre duas faixas do mesmo dia.
 * Sobreposição e horários fora do passo de 5 min são conferidos pela API, que responde com a mensagem.
 */
export function EditorGrade({ inicial, somenteLeitura, aoSalvar }: {
  inicial: Grade;
  somenteLeitura?: boolean;
  aoSalvar: (grade: Grade) => Promise<string | null>;
}) {
  const [grade, setGrade] = useState<Grade>(inicial);
  const [alterada, setAlterada] = useState(false);
  const [salvando, setSalvando] = useState(false);
  const [erro, setErro] = useState<string | null>(null);
  const prefixo = useId();

  function mudar(nova: Grade) {
    setGrade(nova);
    setAlterada(true);
    setErro(null);
  }

  const mudarDia = (dia: DiaSemana, faixas: Faixa[]) => mudar({ ...grade, [dia]: faixas });

  async function salvar() {
    setSalvando(true);
    const mensagem = await aoSalvar(grade);
    setSalvando(false);
    setErro(mensagem);
    if (!mensagem) setAlterada(false);
  }

  const horas = horasNaSemana(grade);

  return (
    <div className="space-y-4">
      <ul className="divide-y divide-stone-100 rounded-lg border border-stone-200">
        {ORDEM_DIAS.map((dia) => {
          const faixas = grade[dia];
          const trabalha = faixas.length > 0;
          const idDia = `${prefixo}-dia-${dia}`;
          return (
            <li key={dia} className="flex flex-col gap-3 p-3 sm:flex-row sm:items-start">
              <label className="flex w-36 shrink-0 items-center gap-2 pt-2 text-sm font-medium text-stone-800">
                <input
                  type="checkbox"
                  className="size-4 accent-marca-700"
                  checked={trabalha}
                  disabled={somenteLeitura}
                  onChange={(e) => mudarDia(dia, e.target.checked ? [proximaFaixa([])] : [])}
                  aria-describedby={idDia}
                />
                {NOMES_DIAS[dia]}
              </label>
              <div id={idDia} className="flex flex-1 flex-col gap-2">
                {!trabalha && <p className="pt-2 text-sm text-stone-500">Não atende</p>}
                {faixas.map((faixa, i) => (
                  <div key={i} className="flex flex-wrap items-center gap-2">
                    <input
                      type="time"
                      step={300}
                      value={faixa.inicio}
                      disabled={somenteLeitura}
                      aria-label={`${NOMES_DIAS[dia]}, início da faixa ${i + 1}`}
                      onChange={(e) => mudarDia(dia, faixas.map((f, j) => (j === i ? { ...f, inicio: e.target.value } : f)))}
                      className="h-9 rounded-lg border border-stone-300 bg-superficie px-2 text-sm disabled:bg-stone-50"
                    />
                    <span className="text-sm text-stone-500">até</span>
                    <input
                      type="time"
                      step={300}
                      value={faixa.fim}
                      disabled={somenteLeitura}
                      aria-label={`${NOMES_DIAS[dia]}, fim da faixa ${i + 1}`}
                      onChange={(e) => mudarDia(dia, faixas.map((f, j) => (j === i ? { ...f, fim: e.target.value } : f)))}
                      className="h-9 rounded-lg border border-stone-300 bg-superficie px-2 text-sm disabled:bg-stone-50"
                    />
                    {!somenteLeitura && (
                      <Botao variante="fantasma" tamanho="sm" onClick={() => mudarDia(dia, faixas.filter((_, j) => j !== i))} aria-label={`Remover faixa ${i + 1} de ${NOMES_DIAS[dia]}`}>
                        Remover
                      </Botao>
                    )}
                  </div>
                ))}
                {!somenteLeitura && trabalha && (
                  <div className="flex flex-wrap gap-2">
                    <Botao variante="fantasma" tamanho="sm" className="text-marca-700" onClick={() => mudarDia(dia, [...faixas, proximaFaixa(faixas)])}>
                      + Faixa (ex.: depois do almoço)
                    </Botao>
                    {dia === 1 && (
                      <Botao variante="fantasma" tamanho="sm" onClick={() => mudar(copiarParaDiasUteis(grade, 1))}>
                        Copiar para terça a sexta
                      </Botao>
                    )}
                  </div>
                )}
              </div>
            </li>
          );
        })}
      </ul>

      <ErroFormulario mensagem={erro} />

      <div className="flex flex-wrap items-center justify-between gap-3">
        <p className="text-sm text-stone-600">
          {horas > 0 ? `${horas.toLocaleString("pt-BR", { maximumFractionDigits: 1 })} horas por semana` : "Sem horários: não aparece para agendamento."}
        </p>
        {!somenteLeitura && (
          <div className="flex gap-2">
            {alterada && <Botao variante="secundario" onClick={() => { setGrade(inicial); setAlterada(false); setErro(null); }}>Descartar</Botao>}
            <Botao carregando={salvando} disabled={!alterada} onClick={() => void salvar()}>Salvar grade</Botao>
          </div>
        )}
      </div>
    </div>
  );
}
