"use client";

import { useState } from "react";
import { mensagemDoErro } from "@/lib/api/cliente";
import { useAtivarServico, useServicos } from "@/lib/api/recursos";
import { useUsuario } from "@/lib/api/sessao";
import type { Servico } from "@/lib/api/tipos";
import { formatarDuracao, formatarMoeda } from "@/lib/formatos";
import { useAvisos } from "@/components/ui/avisos";
import { Botao } from "@/components/ui/botao";
import { CabecalhoPagina, Carregando, Cartao, ErroAoCarregar, Selo, Vazio } from "@/components/ui/estados";
import { Modal } from "@/components/ui/modal";
import { FormularioServico } from "./formulario-servico";

type Filtro = "ativos" | "inativos" | "todos";
type Edicao = { servico?: Servico } | null;

export function TelaServicos() {
  const ehDono = useUsuario().papel === "Dono";
  const consulta = useServicos();
  const ativar = useAtivarServico();
  const avisar = useAvisos();
  const [filtro, setFiltro] = useState<Filtro>("ativos");
  const [edicao, setEdicao] = useState<Edicao>(null);

  const todos = consulta.data ?? [];
  const visiveis = todos.filter((s) => filtro === "todos" || s.ativo === (filtro === "ativos"));

  async function alternar(s: Servico) {
    try {
      await ativar.mutateAsync({ id: s.id, ativo: !s.ativo });
      avisar(s.ativo ? `${s.nome} desativado.` : `${s.nome} reativado.`);
    } catch (erro) {
      avisar(mensagemDoErro(erro), "erro");
    }
  }

  return (
    <>
      <CabecalhoPagina
        titulo="Serviços"
        descricao={ehDono ? "O que sua empresa oferece, com duração e preço." : "Serviços da empresa. Só o dono pode alterar."}
      >
        {ehDono && <Botao onClick={() => setEdicao({})}>Novo serviço</Botao>}
      </CabecalhoPagina>

      <Cartao>
        <div className="flex gap-1 border-b border-stone-200 p-3" role="group" aria-label="Filtrar serviços">
          {(["ativos", "inativos", "todos"] as const).map((f) => (
            <button
              key={f}
              type="button"
              onClick={() => setFiltro(f)}
              aria-pressed={filtro === f}
              className={`rounded-lg px-3 py-1.5 text-sm font-medium capitalize ${filtro === f ? "bg-stone-900 text-stone-50" : "text-stone-600 hover:bg-stone-100"}`}
            >
              {f}
            </button>
          ))}
        </div>

        {consulta.isPending ? (
          <Carregando />
        ) : consulta.isError ? (
          <ErroAoCarregar erro={consulta.error} tentarDeNovo={() => void consulta.refetch()} />
        ) : visiveis.length === 0 ? (
          todos.length === 0 ? (
            <Vazio titulo="Nenhum serviço cadastrado.">{ehDono ? "Comece pelo que você mais atende." : "Peça ao dono para cadastrar."}</Vazio>
          ) : (
            <Vazio titulo={filtro === "inativos" ? "Nenhum serviço desativado." : "Nenhum serviço ativo."} />
          )
        ) : (
          <ul className="divide-y divide-stone-100" aria-label="Serviços">
            {visiveis.map((s) => (
              <li key={s.id} className="flex flex-col gap-2 px-4 py-3 sm:flex-row sm:items-center sm:gap-4">
                <div className="min-w-0 flex-1">
                  <p className="flex items-center gap-2 font-medium text-stone-900">
                    <span className="truncate">{s.nome}</span>
                    {!s.ativo && <Selo ativo={false}>Inativo</Selo>}
                  </p>
                  <p className="text-sm text-stone-600">
                    {formatarDuracao(s.duracaoMinutos)}
                    {s.intervaloAposMinutos > 0 && <> + {formatarDuracao(s.intervaloAposMinutos)} de intervalo</>}
                    {" · "}
                    <span className="font-medium text-stone-800">{formatarMoeda(s.preco)}</span>
                  </p>
                </div>
                {ehDono && (
                  <div className="flex gap-1">
                    <Botao variante="fantasma" tamanho="sm" onClick={() => setEdicao({ servico: s })} aria-label={`Editar ${s.nome}`}>Editar</Botao>
                    <Botao variante="fantasma" tamanho="sm" disabled={ativar.isPending} onClick={() => void alternar(s)}>
                      {s.ativo ? "Desativar" : "Reativar"}
                    </Botao>
                  </div>
                )}
              </li>
            ))}
          </ul>
        )}
      </Cartao>

      <Modal
        aberto={edicao !== null}
        aoFechar={() => setEdicao(null)}
        titulo={edicao?.servico ? "Editar serviço" : "Novo serviço"}
        descricao={edicao?.servico ? "Agendamentos já marcados mantêm o preço e a duração da época." : undefined}
      >
        {edicao && (
          <FormularioServico
            key={edicao.servico?.id ?? "novo"}
            servico={edicao.servico}
            aoCancelar={() => setEdicao(null)}
            aoSalvar={(s) => {
              avisar(edicao.servico ? "Serviço atualizado." : `${s.nome} cadastrado.`);
              setEdicao(null);
            }}
          />
        )}
      </Modal>
    </>
  );
}
