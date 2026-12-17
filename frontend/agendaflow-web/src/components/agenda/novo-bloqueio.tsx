"use client";

import { useState } from "react";
import { dataDe, dataPorExtenso, horaDe, minutosDe, somarDias, type Data } from "@/lib/agenda";
import { useCriarBloqueio } from "@/lib/api/recursos";
import type { Agendamento, ProfissionalDetalhe } from "@/lib/api/tipos";
import { formatarTelefone } from "@/lib/formatos";
import { mensagemComCampos } from "@/lib/formularios";
import { useAvisos } from "@/components/ui/avisos";
import { Botao } from "@/components/ui/botao";
import { CampoTexto, ErroFormulario, Selecao } from "@/components/ui/campos";

/**
 * Folga, feriado, manutenção: tira horários da agenda de um profissional ou da empresa toda.
 * Pode ficar por cima de agendamentos já marcados; eles não são cancelados, e a tela lista quem avisar.
 */
export function NovoBloqueio({ data: dataInicial, profissionalId: profissionalInicial, profissionais, aoFechar }: {
  data: Data;
  profissionalId: string | null;
  profissionais: ProfissionalDetalhe[];
  aoFechar: () => void;
}) {
  const criar = useCriarBloqueio();
  const avisar = useAvisos();
  const [profissionalId, setProfissionalId] = useState(profissionalInicial ?? "");
  const [diaInteiro, setDiaInteiro] = useState(false);
  const [dataInicio, setDataInicio] = useState(dataInicial);
  const [horaInicio, setHoraInicio] = useState("12:00");
  const [dataFim, setDataFim] = useState(dataInicial);
  const [horaFim, setHoraFim] = useState("13:00");
  const [motivo, setMotivo] = useState("");
  const [erro, setErro] = useState<string | null>(null);
  const [afetados, setAfetados] = useState<Agendamento[] | null>(null);

  async function enviar(e: React.FormEvent) {
    e.preventDefault();
    setErro(null);
    const inicio = diaInteiro ? `${dataInicio}T00:00` : `${dataInicio}T${horaInicio}`;
    const fim = diaInteiro ? `${somarDias(dataFim, 1)}T00:00` : `${dataFim}T${horaFim}`;
    if (fim <= inicio) return setErro("O fim precisa ser depois do início.");
    try {
      const criado = await criar.mutateAsync({ profissionalId: profissionalId || null, inicio, fim, motivo: motivo.trim() || null });
      if (criado.agendamentosAfetados.length > 0) setAfetados(criado.agendamentosAfetados);
      else {
        avisar("Bloqueio criado.");
        aoFechar();
      }
    } catch (falha) {
      setErro(mensagemComCampos(falha));
    }
  }

  if (afetados) {
    return (
      <div className="space-y-4">
        <div role="status" className="rounded-lg border border-amber-200 bg-amber-50 px-3 py-2 text-sm text-amber-900">
          Bloqueio criado. {afetados.length === 1 ? "Um agendamento continua marcado" : `${afetados.length} agendamentos continuam marcados`} neste
          período: avise os clientes e remarque ou cancele.
        </div>
        <ul className="divide-y divide-stone-100 rounded-lg border border-stone-200 text-sm" aria-label="Agendamentos no período bloqueado">
          {afetados.map((a) => (
            <li key={a.id} className="flex flex-wrap items-center justify-between gap-2 px-3 py-2">
              <span>
                <span className="font-medium text-stone-900">{a.clienteNome}</span>
                <span className="text-stone-600"> · {formatarTelefone(a.clienteTelefone)}</span>
              </span>
              <span className="text-stone-600">
                {dataPorExtenso(dataDe(a.inicio)).split(",")[1]?.trim()}, {horaDe(minutosDe(a.inicio))} · {a.profissionalNome}
              </span>
            </li>
          ))}
        </ul>
        <div className="flex justify-end">
          <Botao onClick={aoFechar}>Entendi</Botao>
        </div>
      </div>
    );
  }

  return (
    <form onSubmit={enviar} noValidate className="space-y-4">
      <ErroFormulario mensagem={erro} />
      <Selecao rotulo="Agenda" value={profissionalId} onChange={(e) => setProfissionalId(e.target.value)}>
        <option value="">Empresa toda (todos os profissionais)</option>
        {profissionais.filter((p) => p.ativo).map((p) => <option key={p.id} value={p.id}>{p.nome}</option>)}
      </Selecao>
      <label className="flex items-center gap-2 text-sm text-stone-700">
        <input type="checkbox" className="size-4 accent-marca-700" checked={diaInteiro} onChange={(e) => setDiaInteiro(e.target.checked)} />
        Dia inteiro
      </label>
      <div className="grid gap-4 sm:grid-cols-2">
        <CampoTexto rotulo={diaInteiro ? "Primeiro dia" : "Início"} type="date" value={dataInicio}
          onChange={(e) => { if (!e.target.value) return; setDataInicio(e.target.value); if (dataFim < e.target.value) setDataFim(e.target.value); }} />
        {!diaInteiro && <CampoTexto rotulo="Hora de início" type="time" step={300} value={horaInicio} onChange={(e) => setHoraInicio(e.target.value)} />}
        <CampoTexto rotulo={diaInteiro ? "Último dia" : "Fim"} type="date" value={dataFim} min={dataInicio} onChange={(e) => e.target.value && setDataFim(e.target.value)} />
        {!diaInteiro && <CampoTexto rotulo="Hora do fim" type="time" step={300} value={horaFim} onChange={(e) => setHoraFim(e.target.value)} />}
      </div>
      <CampoTexto rotulo="Motivo" opcional placeholder="Ex.: Médico, feriado, manutenção" maxLength={200} value={motivo} onChange={(e) => setMotivo(e.target.value)} />
      <div className="flex justify-end gap-2 pt-2">
        <Botao variante="secundario" onClick={aoFechar}>Cancelar</Botao>
        <Botao type="submit" carregando={criar.isPending}>Bloquear</Botao>
      </div>
    </form>
  );
}
