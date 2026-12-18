"use client";

import Link from "next/link";
import { usePathname, useRouter, useSearchParams } from "next/navigation";
import { useState } from "react";
import {
  dataCurta, dataDe, diaDaSemana, diaSemanaCurto, diasDaSemana, ehData, expediente, navegar, periodoDaVisao,
  tituloDoPeriodo, type Data, type Visao,
} from "@/lib/agenda";
import { mensagemDoErro } from "@/lib/api/cliente";
import { useAgendamentos, useBloqueios, useExcluirBloqueio, useProfissionais } from "@/lib/api/recursos";
import type { Agendamento, Bloqueio, ProfissionalDetalhe } from "@/lib/api/tipos";
import { useAvisos } from "@/components/ui/avisos";
import { Botao, Girando } from "@/components/ui/botao";
import { Confirmacao } from "@/components/ui/confirmacao";
import { CabecalhoPagina, Carregando, Cartao, ErroAoCarregar, Vazio } from "@/components/ui/estados";
import { Modal } from "@/components/ui/modal";
import { DetalheAgendamento } from "./detalhe-agendamento";
import { GradeHoras, type ColunaGrade } from "./grade-horas";
import { NovoAgendamento, type InicioNovo } from "./novo-agendamento";
import { NovoBloqueio } from "./novo-bloqueio";
import { useAgora } from "./use-agora";
import { VisaoMes } from "./visao-mes";

const VISOES: { valor: Visao; rotulo: string }[] = [
  { valor: "dia", rotulo: "Dia" },
  { valor: "semana", rotulo: "Semana" },
  { valor: "mes", rotulo: "Mês" },
];

const ehVisao = (v: string | null): v is Visao => v === "dia" || v === "semana" || v === "mes";

/** Bloqueio vale para a coluna: os da empresa toda sempre; os de um profissional, só na agenda dele. */
const valePara = (b: Bloqueio, profissionalId: string | null) => b.profissionalId === null || b.profissionalId === profissionalId;

/** Encosta no dia (bloqueio que termina à meia-noite não aparece no dia seguinte). */
const tocaODia = (inicio: string, fim: string, dia: Data) => dataDe(inicio) <= dia && fim > `${dia}T00:00:00`;

/**
 * Agenda do painel. O que está na tela (visão, data, profissional) fica no endereço: voltar no navegador e
 * recarregar mantêm a mesma tela. Horários sempre no fuso da empresa.
 */
export function TelaAgenda() {
  const parametros = useSearchParams();
  const router = useRouter();
  const caminho = usePathname();
  const agora = useAgora();
  const avisar = useAvisos();

  const visaoUrl = parametros.get("visao");
  const visao: Visao = ehVisao(visaoUrl) ? visaoUrl : window.matchMedia("(min-width: 768px)").matches ? "semana" : "dia";
  const dataUrl = parametros.get("data");
  const data: Data = ehData(dataUrl) ? dataUrl : agora.data;
  const filtro = parametros.get("profissional") ?? "";
  const mostrarCancelados = parametros.get("cancelados") === "1";

  function ir(mudancas: Record<string, string | null>) {
    const novos = new URLSearchParams(parametros);
    for (const [chave, valor] of Object.entries(mudancas)) {
      if (valor) novos.set(chave, valor);
      else novos.delete(chave);
    }
    router.push(`${caminho}?${novos}`, { scroll: false });
  }

  const { de, ate } = periodoDaVisao(visao, data);
  const consultaAgendamentos = useAgendamentos(de, ate);
  const consultaBloqueios = useBloqueios(de, ate);
  const consultaProfissionais = useProfissionais();
  const excluirBloqueio = useExcluirBloqueio();

  const [novo, setNovo] = useState<InicioNovo | null>(null);
  const [detalheId, setDetalheId] = useState<string | null>(null);
  const [novoBloqueio, setNovoBloqueio] = useState<{ data: Data; profissionalId: string | null } | null>(null);
  const [bloqueioAberto, setBloqueioAberto] = useState<Bloqueio | null>(null);

  const todosAgendamentos = consultaAgendamentos.data ?? [];
  const bloqueios = consultaBloqueios.data ?? [];
  const todosProfissionais = consultaProfissionais.data ?? [];
  // Ativos, mais quem foi desativado mas ainda tem agendamento no período.
  const profissionais = todosProfissionais.filter((p) => p.ativo || todosAgendamentos.some((a) => a.profissionalId === p.id));
  const escolhido = profissionais.find((p) => p.id === filtro) ?? null;

  const agendamentos = todosAgendamentos.filter(
    (a) => (mostrarCancelados || a.status !== "Cancelado") && (!escolhido || a.profissionalId === escolhido.id),
  );
  const detalhe = detalheId ? todosAgendamentos.find((a) => a.id === detalheId) ?? null : null;
  const doDia = (dia: Data, lista: Agendamento[]) => lista.filter((a) => tocaODia(a.inicio, a.ocupadoAte, dia));
  const bloqueiosDoDia = (dia: Data, profissionalId: string | null) =>
    bloqueios.filter((b) => valePara(b, profissionalId) && tocaODia(b.inicio, b.fim, dia));

  function colunas(): ColunaGrade[] {
    if (visao === "dia") {
      return (escolhido ? [escolhido] : profissionais).map((p) => ({
        chave: p.id,
        titulo: <span className="font-medium text-stone-800">{p.nome}</span>,
        data,
        profissionalId: p.id,
        expediente: expediente(p.horarios, diaDaSemana(data)),
        agendamentos: doDia(data, agendamentos.filter((a) => a.profissionalId === p.id)),
        bloqueios: bloqueiosDoDia(data, p.id),
      }));
    }
    return diasDaSemana(data).map((dia) => ({
      chave: dia,
      titulo: (
        <button type="button" onClick={() => ir({ visao: "dia", data: dia })} className="rounded px-1 hover:bg-stone-100">
          <span className="capitalize text-stone-500">{diaSemanaCurto(dia).replace(".", "")}</span>{" "}
          <span className={`font-medium ${dia === agora.data ? "text-marca-700" : "text-stone-800"}`}>{dataCurta(dia)}</span>
        </button>
      ),
      data: dia,
      profissionalId: escolhido?.id ?? null,
      expediente: (escolhido ? [escolhido] : profissionais).flatMap((p) => expediente(p.horarios, diaDaSemana(dia))),
      agendamentos: doDia(dia, agendamentos),
      // Vendo todos, um bloqueio de um profissional não fecha o dia: só os da empresa aparecem.
      bloqueios: bloqueiosDoDia(dia, escolhido?.id ?? null),
      destaque: dia === agora.data,
    }));
  }

  const carregandoPrimeiraVez = consultaAgendamentos.isPending || consultaProfissionais.isPending || consultaBloqueios.isPending;
  const erro = consultaAgendamentos.error ?? consultaProfissionais.error ?? consultaBloqueios.error;

  async function confirmarExclusao() {
    if (!bloqueioAberto) return;
    try {
      await excluirBloqueio.mutateAsync(bloqueioAberto.id);
      avisar("Bloqueio excluído.");
      setBloqueioAberto(null);
    } catch (falha) {
      avisar(mensagemDoErro(falha), "erro");
    }
  }

  return (
    <>
      <CabecalhoPagina titulo="Agenda" descricao="Clique num horário vazio para marcar, ou num agendamento para ver e alterar.">
        <Botao variante="secundario" onClick={() => setNovoBloqueio({ data, profissionalId: escolhido?.id ?? null })}>Bloquear horário</Botao>
        <Botao onClick={() => setNovo({ data, profissionalId: escolhido?.id ?? null })}>Novo agendamento</Botao>
      </CabecalhoPagina>

      <Cartao>
        <div className="flex flex-col gap-3 border-b border-stone-200 p-3 lg:flex-row lg:items-center lg:justify-between">
          <div className="flex flex-wrap items-center gap-2">
            <div className="flex items-center">
              <Botao variante="fantasma" tamanho="sm" aria-label="Período anterior" onClick={() => ir({ data: navegar(visao, data, -1) })}>‹</Botao>
              <Botao variante="secundario" tamanho="sm" onClick={() => ir({ data: null })}>Hoje</Botao>
              <Botao variante="fantasma" tamanho="sm" aria-label="Próximo período" onClick={() => ir({ data: navegar(visao, data, 1) })}>›</Botao>
            </div>
            <h2 className="text-base font-semibold text-stone-900 first-letter:uppercase" aria-live="polite">{tituloDoPeriodo(visao, data)}</h2>
            {consultaAgendamentos.isFetching && !carregandoPrimeiraVez && <Girando className="size-4 text-stone-400" />}
          </div>

          <div className="flex flex-wrap items-center gap-2">
            <label className="sr-only" htmlFor="agenda-data">Ir para a data</label>
            <input id="agenda-data" type="date" value={data} onChange={(e) => ehData(e.target.value) && ir({ data: e.target.value })}
              className="h-8 rounded-lg border border-stone-300 bg-superficie px-2 text-sm" />
            <label className="sr-only" htmlFor="agenda-profissional">Profissional</label>
            <select id="agenda-profissional" value={escolhido?.id ?? ""} onChange={(e) => ir({ profissional: e.target.value || null })}
              className="h-8 rounded-lg border border-stone-300 bg-superficie px-2 text-sm">
              <option value="">Todos os profissionais</option>
              {profissionais.map((p) => <option key={p.id} value={p.id}>{p.nome}</option>)}
            </select>
            <div className="flex rounded-lg border border-stone-300 p-0.5" role="group" aria-label="Visão">
              {VISOES.map((v) => (
                <button key={v.valor} type="button" aria-pressed={visao === v.valor} onClick={() => ir({ visao: v.valor })}
                  className={`rounded-md px-3 py-1 text-sm font-medium ${visao === v.valor ? "bg-stone-900 text-stone-50" : "text-stone-600 hover:bg-stone-100"}`}>
                  {v.rotulo}
                </button>
              ))}
            </div>
            <label className="flex items-center gap-1.5 text-sm text-stone-600">
              <input type="checkbox" className="size-4 accent-marca-700" checked={mostrarCancelados} onChange={(e) => ir({ cancelados: e.target.checked ? "1" : null })} />
              Cancelados
            </label>
          </div>
        </div>

        {erro ? (
          <ErroAoCarregar erro={erro} tentarDeNovo={() => { consultaAgendamentos.refetch(); consultaProfissionais.refetch(); consultaBloqueios.refetch(); }} />
        ) : carregandoPrimeiraVez ? (
          <Carregando linhas={6} />
        ) : profissionais.length === 0 ? (
          <Vazio titulo="Nenhum profissional ativo.">
            <Link href="/painel/profissionais" className="font-medium text-marca-700 underline">Cadastre um profissional</Link> com serviços e horários de trabalho para usar a agenda.
          </Vazio>
        ) : visao === "mes" ? (
          <VisaoMes
            data={data}
            hoje={agora.data}
            agendamentos={agendamentos}
            bloqueios={bloqueios.filter((b) => valePara(b, escolhido?.id ?? null))}
            aoAbrirDia={(dia) => ir({ visao: "dia", data: dia })}
          />
        ) : (
          <GradeHoras
            colunas={colunas()}
            agora={agora}
            larguraMinima={visao === "dia" ? 160 : 110}
            aoClicarHorario={(c, minutos) => setNovo({ data: c.data, minutos, profissionalId: c.profissionalId })}
            aoAbrirAgendamento={(a) => setDetalheId(a.id)}
            aoAbrirBloqueio={setBloqueioAberto}
          />
        )}
      </Cartao>

      <Modal aberto={novo !== null} aoFechar={() => setNovo(null)} titulo="Novo agendamento" largura="max-w-2xl">
        {novo && (
          <NovoAgendamento
            inicio={novo}
            profissionais={todosProfissionais}
            aoCancelar={() => setNovo(null)}
            aoMarcar={(a) => {
              setNovo(null);
              avisar(`Marcado: ${a.clienteNome}, ${a.inicio.slice(11, 16)} com ${a.profissionalNome}.`);
            }}
          />
        )}
      </Modal>

      <Modal aberto={detalhe !== null} aoFechar={() => setDetalheId(null)} titulo={detalhe ? `${detalhe.clienteNome} · ${detalhe.servicoNome}` : ""} largura="max-w-xl">
        {detalhe && <DetalheAgendamento key={detalhe.id} agendamento={detalhe} profissionais={todosProfissionais} aoFechar={() => setDetalheId(null)} />}
      </Modal>

      <Modal aberto={novoBloqueio !== null} aoFechar={() => setNovoBloqueio(null)} titulo="Bloquear horário"
        descricao="Tira o período da agenda. Agendamentos já marcados não são cancelados." largura="max-w-xl">
        {novoBloqueio && <NovoBloqueio {...novoBloqueio} profissionais={todosProfissionais} aoFechar={() => setNovoBloqueio(null)} />}
      </Modal>

      <Confirmacao
        aberto={bloqueioAberto !== null}
        titulo="Excluir bloqueio?"
        mensagem={bloqueioAberto ? descreverBloqueio(bloqueioAberto, todosProfissionais) : ""}
        rotuloConfirmar="Excluir bloqueio"
        carregando={excluirBloqueio.isPending}
        aoConfirmar={confirmarExclusao}
        aoCancelar={() => setBloqueioAberto(null)}
      />
    </>
  );
}

function descreverBloqueio(b: Bloqueio, profissionais: ProfissionalDetalhe[]) {
  const quem = b.profissionalId ? profissionais.find((p) => p.id === b.profissionalId)?.nome ?? b.profissionalNome : "Empresa toda";
  const periodo = `${dataCurta(dataDe(b.inicio))} ${b.inicio.slice(11, 16)} até ${dataCurta(dataDe(b.fim))} ${b.fim.slice(11, 16)}`;
  return `${quem} · ${periodo}${b.motivo ? ` · ${b.motivo}` : ""}. Os horários voltam a ficar livres.`;
}
