"use client";

import Link from "next/link";
import { useId, useState, type ReactNode } from "react";
import { dataCurta, dataDe, dataPorExtenso, diaSemanaCurto, minutosDe } from "@/lib/agenda";
import { mensagemDoErro } from "@/lib/api/cliente";
import { useAgendamentos, useMudarAgendamento, usePendentes, useResumoDoMes } from "@/lib/api/recursos";
import { useUsuario } from "@/lib/api/sessao";
import type { Agendamento, ResumoDoMes } from "@/lib/api/tipos";
import { nomeDoMesAnterior, porcentagem, somarMes, variacao } from "@/lib/dashboard";
import { formatarMoeda, horaCurta } from "@/lib/formatos";
import { useAgora } from "@/components/agenda/use-agora";
import { SeloStatus } from "@/components/agenda/status";
import { useAvisos } from "@/components/ui/avisos";
import { Botao } from "@/components/ui/botao";
import { CabecalhoPagina, Carregando, Cartao, ErroAoCarregar, Vazio } from "@/components/ui/estados";
import { LinkDaPaginaPublica, PrimeirosPassos } from "@/components/painel/primeiros-passos";

const tituloMes = new Intl.DateTimeFormat("pt-BR", { month: "long", year: "numeric", timeZone: "UTC" });
const nomeMes = (mes: string) => tituloMes.format(new Date(`${mes}-01T00:00:00Z`));
const linkDoDia = (data: string) => `/painel/agenda?visao=dia&data=${data}`;

/**
 * Início do painel: o que acontece hoje e o que espera confirmação (todos); números do mês (só o dono:
 * faturamento não é para a recepção, e a API também recusa).
 */
export function TelaInicio() {
  const usuario = useUsuario();
  const agora = useAgora();
  const dono = usuario.papel === "Dono";

  return (
    <>
      <CabecalhoPagina titulo={`Olá, ${usuario.nome.split(" ")[0]}`} descricao={capitalizar(dataPorExtenso(agora.data))} />
      <PrimeirosPassos />
      <div className="grid gap-6 lg:grid-cols-2">
        <AgendaDeHoje hoje={agora.data} minutosAgora={agora.minutos} />
        <PedidosPendentes />
      </div>
      {dono && <NumerosDoMes mesAtual={agora.data.slice(0, 7)} />}
      <div className="mt-6">
        <LinkDaPaginaPublica />
      </div>
    </>
  );
}

const capitalizar = (texto: string) => texto.charAt(0).toUpperCase() + texto.slice(1);

function Secao({ titulo, acao, children, className = "" }: { titulo: ReactNode; acao?: ReactNode; children: ReactNode; className?: string }) {
  const id = useId();
  return (
    <section aria-labelledby={id} className={className}>
      <Cartao className="flex h-full flex-col">
        <div className="flex items-center justify-between gap-3 border-b border-stone-100 px-4 py-3 sm:px-5">
          <h2 id={id} className="font-semibold text-stone-900">{titulo}</h2>
          {acao}
        </div>
        <div className="flex-1">{children}</div>
      </Cartao>
    </section>
  );
}

// ---------------- Hoje ----------------

function AgendaDeHoje({ hoje, minutosAgora }: { hoje: string; minutosAgora: number }) {
  const consulta = useAgendamentos(hoje, hoje); // mesma consulta (e cache) da agenda
  const doDia = (consulta.data ?? []).filter((a) => a.status !== "Cancelado");

  return (
    <Secao
      titulo="Hoje"
      acao={<Link href={linkDoDia(hoje)} className="text-sm font-medium text-marca-700 hover:underline">Abrir agenda</Link>}
    >
      {consulta.isPending ? (
        <Carregando linhas={3} />
      ) : consulta.isError ? (
        <ErroAoCarregar erro={consulta.error} tentarDeNovo={() => void consulta.refetch()} />
      ) : doDia.length === 0 ? (
        <Vazio titulo="Nenhum atendimento hoje." />
      ) : (
        <ul className="divide-y divide-stone-100">
          {doDia.map((a) => {
            const passou = minutosDe(a.fim.slice(11, 16)) <= minutosAgora;
            return (
              <li key={a.id} className={`flex items-center gap-3 px-4 py-3 sm:px-5 ${passou ? "text-stone-500" : ""}`}>
                <span className={`w-12 shrink-0 font-medium tabular-nums ${passou ? "" : "text-stone-900"}`}>{horaCurta(a.inicio.slice(11))}</span>
                <span className="min-w-0 flex-1">
                  <span className={`block truncate font-medium ${passou ? "" : "text-stone-900"}`}>{a.clienteNome}</span>
                  <span className="block truncate text-sm text-stone-500">{a.servicoNome} · {a.profissionalNome}</span>
                </span>
                <SeloStatus status={a.status} />
              </li>
            );
          })}
        </ul>
      )}
    </Secao>
  );
}

// ---------------- Pedidos esperando confirmação ----------------

function PedidosPendentes() {
  const consulta = usePendentes();
  const total = consulta.data?.total ?? 0;

  return (
    <Secao
      titulo={
        <>
          Pedidos para confirmar
          {total > 0 && (
            <span className="ml-2 inline-flex min-w-6 justify-center rounded-full bg-amber-100 px-2 py-0.5 text-xs font-semibold text-amber-900">
              {total}
            </span>
          )}
        </>
      }
    >
      {consulta.isPending ? (
        <Carregando linhas={3} />
      ) : consulta.isError ? (
        <ErroAoCarregar erro={consulta.error} tentarDeNovo={() => void consulta.refetch()} />
      ) : total === 0 ? (
        <Vazio titulo="Nada esperando confirmação.">Pedidos feitos pela sua página aparecem aqui.</Vazio>
      ) : (
        <>
          <ul className="divide-y divide-stone-100">
            {consulta.data.itens.map((a) => <Pedido key={a.id} agendamento={a} />)}
          </ul>
          {total > consulta.data.itens.length && (
            <p className="border-t border-stone-100 px-4 py-3 text-sm text-stone-600 sm:px-5">
              E mais {total - consulta.data.itens.length}. Confirme estes primeiro, ou veja todos na agenda.
            </p>
          )}
        </>
      )}
    </Secao>
  );
}

function Pedido({ agendamento: a }: { agendamento: Agendamento }) {
  const mudar = useMudarAgendamento();
  const avisar = useAvisos();
  const dia = dataDe(a.inicio);

  async function confirmar() {
    try {
      await mudar.mutateAsync({ id: a.id, acao: "confirmar", versao: a.versao });
      avisar(`Horário de ${a.clienteNome.split(" ")[0]} confirmado.`);
    } catch (erro) {
      avisar(mensagemDoErro(erro), "erro");
    }
  }

  return (
    <li className="flex flex-wrap items-center gap-x-3 gap-y-2 px-4 py-3 sm:px-5">
      <Link href={linkDoDia(dia)} className="min-w-0 flex-1 hover:underline">
        <span className="block font-medium text-stone-900">
          <span className="capitalize">{diaSemanaCurto(dia).replace(".", "")}</span> {dataCurta(dia)} às {horaCurta(a.inicio.slice(11))}
        </span>
        <span className="block truncate text-sm text-stone-600">{a.clienteNome} · {a.servicoNome} com {a.profissionalNome}</span>
      </Link>
      <Botao tamanho="sm" carregando={mudar.isPending} onClick={() => void confirmar()} aria-label={`Confirmar ${a.clienteNome}, ${dataCurta(dia)} às ${horaCurta(a.inicio.slice(11))}`}>
        Confirmar
      </Botao>
    </li>
  );
}

// ---------------- Números do mês (dono) ----------------

function NumerosDoMes({ mesAtual }: { mesAtual: string }) {
  const [mes, setMes] = useState(mesAtual);
  const consulta = useResumoDoMes(mes);
  const id = useId();

  return (
    <section aria-labelledby={id} className="mt-8">
      <div className="mb-3 flex flex-wrap items-center justify-between gap-2">
        <h2 id={id} className="text-lg font-semibold text-stone-900">Números do mês</h2>
        <div className="flex items-center gap-1">
          <Botao variante="fantasma" tamanho="sm" aria-label="Mês anterior" onClick={() => setMes(somarMes(mes, -1))}>‹</Botao>
          <span className="min-w-36 text-center text-sm font-medium text-stone-800 first-letter:uppercase" aria-live="polite">{nomeMes(mes)}</span>
          <Botao variante="fantasma" tamanho="sm" aria-label="Próximo mês" disabled={mes >= mesAtual} onClick={() => setMes(somarMes(mes, 1))}>›</Botao>
        </div>
      </div>
      {consulta.isPending ? (
        <Cartao><Carregando linhas={3} /></Cartao>
      ) : consulta.isError ? (
        <Cartao><ErroAoCarregar erro={consulta.error} tentarDeNovo={() => void consulta.refetch()} /></Cartao>
      ) : (
        <Resumo dados={consulta.data} carregando={consulta.isPlaceholderData} />
      )}
    </section>
  );
}

function Resumo({ dados, carregando }: { dados: ResumoDoMes; carregando: boolean }) {
  const { atual, anterior } = dados;
  const vs = nomeDoMesAnterior(dados.mes);
  const taxaFalta = porcentagem(atual.faltas, atual.concluidos + atual.faltas);
  const daPagina = porcentagem(atual.daPaginaPublica, atual.total);

  return (
    <div className={`space-y-4 transition-opacity ${carregando ? "opacity-60" : ""}`} aria-busy={carregando || undefined}>
      <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
        <Indicador rotulo="Faturamento realizado" valor={formatarMoeda(atual.faturamentoRealizado)}
          variacao={<Variacao atual={atual.faturamentoRealizado} anterior={anterior.faturamentoRealizado} vs={vs} />}
          nota="Soma dos atendimentos concluídos." />
        <Indicador rotulo="A receber" valor={formatarMoeda(atual.faturamentoEmAberto)}
          nota={`${atual.emAberto} ${atual.emAberto === 1 ? "agendamento pendente ou confirmado" : "agendamentos pendentes ou confirmados"}.`} />
        <Indicador rotulo="Atendimentos concluídos" valor={String(atual.concluidos)}
          variacao={<Variacao atual={atual.concluidos} anterior={anterior.concluidos} vs={vs} />} />
        <Indicador rotulo="Faltas" valor={String(atual.faltas)}
          nota={taxaFalta === null ? "Nenhum atendimento encerrado ainda." : `${taxaFalta}% dos atendimentos encerrados.`} />
      </div>
      <p className="text-sm text-stone-600">
        {atual.total} {atual.total === 1 ? "agendamento" : "agendamentos"} no mês
        {atual.total > 0 && <>, {atual.cancelados} {atual.cancelados === 1 ? "cancelado" : "cancelados"}</>}
        {daPagina !== null && <> · {atual.daPaginaPublica} pela página de agendamento ({daPagina}%)</>}.
      </p>
      <div className="grid gap-4 lg:grid-cols-2">
        <Secao titulo="Atendimentos por profissional">
          <Barras
            vazio="Nenhum atendimento no mês."
            itens={dados.profissionais.map((p) => ({
              id: p.profissionalId, nome: p.nome, valor: p.atendimentos,
              detalhe: p.faturamento > 0 ? `${formatarMoeda(p.faturamento)} realizados` : undefined,
            }))}
          />
        </Secao>
        <Secao titulo="Serviços mais procurados">
          <Barras
            vazio="Nenhum serviço marcado no mês."
            itens={dados.servicos.map((s) => ({ id: s.servicoId, nome: s.nome, valor: s.agendamentos }))}
          />
        </Secao>
      </div>
    </div>
  );
}

function Indicador({ rotulo, valor, variacao, nota }: { rotulo: string; valor: string; variacao?: ReactNode; nota?: string }) {
  return (
    <Cartao className="p-4">
      <p className="text-sm text-stone-600">{rotulo}</p>
      <p className="mt-1 text-2xl font-semibold tracking-tight text-stone-900">{valor}</p>
      {variacao}
      {nota && <p className="mt-1 text-sm text-stone-500">{nota}</p>}
    </Cartao>
  );
}

/** Subir é bom para os dois números que usam isto (faturamento e concluídos). A seta e o texto dizem o sentido; a cor só reforça. */
function Variacao({ atual, anterior, vs }: { atual: number; anterior: number; vs: string }) {
  const v = variacao(atual, anterior);
  if (v.sentido === "sem-base") return <p className="mt-1 text-sm text-stone-500">Sem movimento em {vs}.</p>;
  if (v.sentido === "igual") return <p className="mt-1 text-sm text-stone-500">Igual a {vs}.</p>;
  const subiu = v.sentido === "subiu";
  return (
    <p className={`mt-1 text-sm font-medium ${subiu ? "text-marca-700" : "text-rose-700"}`}>
      <span aria-hidden="true">{subiu ? "↑" : "↓"} </span>
      {subiu ? "Subiu" : "Caiu"} {v.porcento}% em relação a {vs}
    </p>
  );
}

/**
 * Barras horizontais de uma série só (uma cor, sem legenda): nome e número em texto, a barra abaixo,
 * todas a partir da mesma base e na escala do maior valor. O texto já diz tudo; a barra é só para comparar.
 */
function Barras({ itens, vazio }: { itens: { id: string; nome: string; valor: number; detalhe?: string }[]; vazio: string }) {
  if (itens.length === 0) return <Vazio titulo={vazio} />;
  const maior = Math.max(...itens.map((i) => i.valor), 1);
  return (
    <ul className="space-y-3 px-4 py-4 sm:px-5">
      {itens.map((i) => (
        <li key={i.id}>
          <div className="flex items-baseline justify-between gap-3 text-sm">
            <span className="min-w-0 truncate text-stone-800">
              {i.nome}
              {i.detalhe && <span className="text-stone-500"> · {i.detalhe}</span>}
            </span>
            <span className="font-semibold tabular-nums text-stone-900">{i.valor}</span>
          </div>
          <div className="mt-1.5 h-2.5" aria-hidden="true">
            <div className="h-full rounded-r bg-marca-600" style={{ width: `${(i.valor / maior) * 100}%` }} />
          </div>
        </li>
      ))}
    </ul>
  );
}
