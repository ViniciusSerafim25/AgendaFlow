"use client";

import Link from "next/link";
import { useState } from "react";
import { dataDe, dataPorExtenso } from "@/lib/agenda";
import { useHistoricoDoCliente } from "@/lib/api/recursos";
import type { Cliente } from "@/lib/api/tipos";
import { formatarMoeda, horaCurta } from "@/lib/formatos";
import { SeloStatus } from "@/components/agenda/status";
import { Botao } from "@/components/ui/botao";
import { Carregando, ErroAoCarregar, Vazio } from "@/components/ui/estados";

const POR_PAGINA = 10;
const quando = (dataHora: string) => `${dataPorExtenso(dataDe(dataHora))}, ${horaCurta(dataHora.slice(11))}`;

/** Resumo e agendamentos do cliente, do mais recente para o mais antigo. Cada um abre o dia na agenda. */
export function HistoricoCliente({ cliente }: { cliente: Cliente }) {
  const [pagina, setPagina] = useState(1);
  const consulta = useHistoricoDoCliente(cliente.id, pagina);

  if (consulta.isPending) return <Carregando linhas={4} />;
  if (consulta.isError) return <ErroAoCarregar erro={consulta.error} tentarDeNovo={() => void consulta.refetch()} />;

  const { resumo, agendamentos } = consulta.data;
  const totalPaginas = Math.max(1, Math.ceil(agendamentos.total / POR_PAGINA));
  if (agendamentos.total === 0) return <Vazio titulo="Nenhum agendamento ainda." />;

  return (
    <div className="space-y-4">
      <dl className="grid grid-cols-2 gap-3 sm:grid-cols-4">
        <Numero rotulo="Atendimentos" valor={String(resumo.atendimentos)} />
        <Numero rotulo="Faltas" valor={String(resumo.faltas)} />
        <Numero rotulo="Cancelados" valor={String(resumo.cancelados)} />
        <Numero rotulo="Total gasto" valor={formatarMoeda(resumo.totalGasto)} />
      </dl>
      <p className="text-sm text-stone-600">
        {resumo.proximoAgendamento ? <>Próximo horário: <span className="font-medium text-stone-800">{quando(resumo.proximoAgendamento)}</span>. </> : "Nenhum horário marcado. "}
        {resumo.ultimoAtendimento && <>Último atendimento: {quando(resumo.ultimoAtendimento)}.</>}
      </p>
      <ul className={`divide-y divide-stone-100 rounded-lg border border-stone-200 ${consulta.isPlaceholderData ? "opacity-60" : ""}`} aria-label={`Agendamentos de ${cliente.nome}`}>
        {agendamentos.itens.map((a) => (
          <li key={a.id}>
            <Link href={`/painel/agenda?visao=dia&data=${dataDe(a.inicio)}`} className="flex items-center gap-3 px-3 py-2.5 hover:bg-stone-50">
              <span className="min-w-0 flex-1">
                <span className="block text-sm font-medium text-stone-900 first-letter:uppercase">{quando(a.inicio)}</span>
                <span className="block truncate text-sm text-stone-600">
                  {a.servicoNome} com {a.profissionalNome} · {formatarMoeda(a.preco)}
                  {a.origem === "PaginaPublica" && " · pela página"}
                </span>
              </span>
              <SeloStatus status={a.status} />
            </Link>
          </li>
        ))}
      </ul>
      {totalPaginas > 1 && (
        <div className="flex items-center justify-end gap-2 text-sm text-stone-600">
          <Botao variante="secundario" tamanho="sm" disabled={pagina <= 1} onClick={() => setPagina((p) => p - 1)}>Mais recentes</Botao>
          <span aria-live="polite">{pagina} de {totalPaginas}</span>
          <Botao variante="secundario" tamanho="sm" disabled={pagina >= totalPaginas} onClick={() => setPagina((p) => p + 1)}>Mais antigos</Botao>
        </div>
      )}
    </div>
  );
}

function Numero({ rotulo, valor }: { rotulo: string; valor: string }) {
  return (
    <div className="rounded-lg bg-stone-50 px-3 py-2">
      <dt className="text-xs text-stone-500">{rotulo}</dt>
      <dd className="text-lg font-semibold text-stone-900">{valor}</dd>
    </div>
  );
}
