"use client";

import Link from "next/link";
import { useSearchParams } from "next/navigation";
import { useState } from "react";
import { dataDe, dataPorExtenso, horaDe, minutosDe } from "@/lib/agenda";
import { ErroApi, mensagemDoErro } from "@/lib/api/cliente";
import { useAgendamentoPublico, useCancelarPublico } from "@/lib/api/publico";
import type { AgendamentoPublico } from "@/lib/api/tipos";
import { formatarMoeda } from "@/lib/formatos";
import { Botao, Girando } from "@/components/ui/botao";
import { ErroFormulario } from "@/components/ui/campos";

const TITULO: Record<AgendamentoPublico["status"], string> = {
  Pendente: "Pedido recebido",
  Confirmado: "Horário confirmado",
  Concluido: "Atendimento realizado",
  Cancelado: "Agendamento cancelado",
  NaoCompareceu: "Horário não comparecido",
};

/**
 * O agendamento visto pelo cliente, pelo link secreto. Logo depois de marcar (?novo=1) a página pede para
 * guardar o link: é a única forma de voltar aqui sem falar com a empresa (o e-mail com ele chega na etapa 9).
 */
export function LinkDoCliente({ slug, codigo }: { slug: string; codigo: string }) {
  const novo = useSearchParams().get("novo") === "1";
  const consulta = useAgendamentoPublico(slug, codigo);
  const cancelar = useCancelarPublico(slug, codigo);
  const [confirmando, setConfirmando] = useState(false);
  const [copiado, setCopiado] = useState(false);

  if (consulta.isPending) return <p className="flex items-center justify-center gap-2 py-12 text-stone-500"><Girando /> Carregando…</p>;
  if (consulta.isError) {
    const naoExiste = consulta.error instanceof ErroApi && consulta.error.status === 404;
    return (
      <div role="alert" className="rounded-xl border border-stone-200 bg-superficie p-6 text-center">
        <p className="font-medium text-stone-900">{naoExiste ? "Agendamento não encontrado." : "Não foi possível carregar."}</p>
        <p className="mt-1 text-sm text-stone-600">{naoExiste ? "Confira se o link foi copiado inteiro." : mensagemDoErro(consulta.error)}</p>
      </div>
    );
  }

  const a = consulta.data;
  const cancelado = a.status === "Cancelado";
  const endereco = typeof window === "undefined" ? "" : window.location.href.replace(/[?#].*$/, "");

  async function copiar() {
    await navigator.clipboard.writeText(endereco);
    setCopiado(true);
  }

  return (
    <div className="space-y-5">
      <div className={`rounded-xl p-5 ${cancelado ? "bg-stone-100" : a.status === "Pendente" ? "bg-amber-50" : "bg-marca-50"}`}>
        <h2 className="text-xl font-semibold text-stone-900">{TITULO[a.status]}</h2>
        {a.status === "Pendente" && <p className="mt-1 text-sm text-amber-900">A empresa vai confirmar o seu horário. Ele já está reservado para você.</p>}
        {cancelado && <p className="mt-1 text-sm text-stone-700">O horário foi liberado.</p>}
      </div>

      <dl className="divide-y divide-stone-100 rounded-xl border border-stone-200 bg-superficie text-sm">
        <Linha rotulo="Serviço">{a.servicoNome} · {formatarMoeda(a.preco)}</Linha>
        <Linha rotulo="Quando"><span className="first-letter:uppercase">{dataPorExtenso(dataDe(a.inicio))}</span>, {horaDe(minutosDe(a.inicio))} às {horaDe(minutosDe(a.fim))}</Linha>
        <Linha rotulo="Com">{a.profissionalNome}</Linha>
      </dl>

      {novo && !cancelado && (
        <div className="rounded-xl border border-marca-200 bg-superficie p-4">
          <p className="text-sm font-medium text-stone-900">Guarde este link</p>
          <p className="mt-1 text-sm text-stone-600">É por ele que você vê ou cancela este agendamento.</p>
          <div className="mt-3 flex gap-2">
            <input readOnly value={endereco} aria-label="Link do seu agendamento" onFocus={(e) => e.target.select()}
              className="h-10 min-w-0 flex-1 rounded-lg border border-stone-300 bg-stone-50 px-3 text-sm text-stone-700" />
            <Botao variante="secundario" onClick={copiar}>{copiado ? "Copiado" : "Copiar"}</Botao>
          </div>
        </div>
      )}

      {!cancelado && (
        a.podeCancelar ? (
          confirmando ? (
            <div className="space-y-3 rounded-xl border border-red-200 bg-red-50 p-4">
              <p className="text-sm text-red-900">Cancelar este agendamento? O horário fica livre para outra pessoa.</p>
              <ErroFormulario mensagem={cancelar.isError ? mensagemDoErro(cancelar.error) : null} />
              <div className="flex gap-2">
                <Botao variante="secundario" onClick={() => setConfirmando(false)}>Voltar</Botao>
                <Botao variante="perigo" carregando={cancelar.isPending} onClick={() => cancelar.mutate()}>Sim, cancelar</Botao>
              </div>
            </div>
          ) : (
            <Botao variante="secundario" className="w-full" onClick={() => setConfirmando(true)}>Cancelar agendamento</Botao>
          )
        ) : (
          a.status === "Pendente" || a.status === "Confirmado" ? (
            <p className="text-center text-sm text-stone-600">
              O cancelamento pela internet ia até {horaDe(minutosDe(a.cancelavelAte))} de {dataPorExtenso(dataDe(a.cancelavelAte))}. Para mudar, fale com a empresa.
            </p>
          ) : null
        )
      )}

      <p className="text-center text-sm">
        <Link href={`/empresa/${slug}`} className="font-medium text-marca-700 underline-offset-2 hover:underline">
          {cancelado ? "Marcar outro horário" : "Voltar para a página da empresa"}
        </Link>
      </p>
    </div>
  );
}

function Linha({ rotulo, children }: { rotulo: string; children: React.ReactNode }) {
  return (
    <div className="flex gap-4 px-4 py-3">
      <dt className="w-20 shrink-0 text-stone-500">{rotulo}</dt>
      <dd className="text-stone-900">{children}</dd>
    </div>
  );
}
