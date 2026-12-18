"use client";

import { useEffect, useState } from "react";
import { useQueryClient } from "@tanstack/react-query";
import { mensagemDoErro } from "@/lib/api/cliente";
import { chaves, obterCliente, useClientes, useExcluirCliente } from "@/lib/api/recursos";
import type { Cliente } from "@/lib/api/tipos";
import { formatarTelefone } from "@/lib/formatos";
import { useAvisos } from "@/components/ui/avisos";
import { Botao } from "@/components/ui/botao";
import { Confirmacao } from "@/components/ui/confirmacao";
import { CabecalhoPagina, Carregando, Cartao, ErroAoCarregar, Vazio } from "@/components/ui/estados";
import { Modal } from "@/components/ui/modal";
import { FormularioCliente } from "./formulario-cliente";
import { HistoricoCliente } from "./historico-cliente";

const POR_PAGINA = 20;

type Edicao = { modo: "novo" } | { modo: "editar"; cliente: Cliente } | null;

export function TelaClientes() {
  const [texto, setTexto] = useState("");
  const [busca, setBusca] = useState("");
  const [pagina, setPagina] = useState(1);
  const [edicao, setEdicao] = useState<Edicao>(null);
  const [excluindo, setExcluindo] = useState<Cliente | null>(null);
  const [historico, setHistorico] = useState<Cliente | null>(null);
  const avisar = useAvisos();
  const consultas = useQueryClient();
  const excluir = useExcluirCliente();

  // Espera a pessoa parar de digitar antes de buscar.
  useEffect(() => {
    const t = setTimeout(() => {
      setBusca(texto);
      setPagina(1);
    }, 300);
    return () => clearTimeout(t);
  }, [texto]);

  const consulta = useClientes(busca, pagina, POR_PAGINA);
  const dados = consulta.data;
  const totalPaginas = dados ? Math.max(1, Math.ceil(dados.total / POR_PAGINA)) : 1;

  async function abrirExistente(id: string) {
    try {
      const cliente = await consultas.fetchQuery({ queryKey: [...chaves.clientes, id], queryFn: () => obterCliente(id) });
      setEdicao({ modo: "editar", cliente });
    } catch (erro) {
      avisar(mensagemDoErro(erro), "erro");
    }
  }

  async function confirmarExclusao() {
    if (!excluindo) return;
    try {
      await excluir.mutateAsync(excluindo.id);
      avisar("Cliente excluído.");
    } catch (erro) {
      avisar(mensagemDoErro(erro), "erro");
    } finally {
      setExcluindo(null);
    }
  }

  return (
    <>
      <CabecalhoPagina titulo="Clientes" descricao="Quem já agendou ou vai agendar com você.">
        <Botao onClick={() => setEdicao({ modo: "novo" })}>Novo cliente</Botao>
      </CabecalhoPagina>

      <Cartao>
        <div className="border-b border-stone-200 p-4">
          <input
            aria-label="Buscar clientes"
            type="search"
            value={texto}
            onChange={(e) => setTexto(e.target.value)}
            placeholder="Buscar por nome, telefone ou e-mail"
            className="h-10 w-full rounded-lg border border-stone-300 bg-superficie px-3 text-sm sm:max-w-sm"
          />
        </div>

        {consulta.isPending ? (
          <Carregando />
        ) : consulta.isError ? (
          <ErroAoCarregar erro={consulta.error} tentarDeNovo={() => void consulta.refetch()} />
        ) : dados!.itens.length === 0 ? (
          busca ? (
            <Vazio titulo="Nenhum cliente encontrado.">Confira a busca ou cadastre um cliente novo.</Vazio>
          ) : (
            <Vazio titulo="Nenhum cliente ainda.">Cadastre o primeiro, ou eles aparecem aqui quando agendarem pela sua página.</Vazio>
          )
        ) : (
          <div className={consulta.isPlaceholderData ? "opacity-60 transition-opacity" : ""}>
            <ul className="divide-y divide-stone-100" aria-label="Clientes">
              {dados!.itens.map((c) => (
                <li key={c.id} className="flex flex-col gap-2 px-4 py-3 sm:flex-row sm:items-center sm:gap-4">
                  <div className="min-w-0 flex-1">
                    <p className="truncate font-medium text-stone-900">{c.nome}</p>
                    <p className="truncate text-sm text-stone-600">
                      {formatarTelefone(c.telefone)}
                      {c.email && <> · {c.email}</>}
                    </p>
                  </div>
                  <div className="flex gap-1">
                    <Botao variante="fantasma" tamanho="sm" onClick={() => setHistorico(c)} aria-label={`Histórico de ${c.nome}`}>
                      Histórico
                    </Botao>
                    <Botao variante="fantasma" tamanho="sm" onClick={() => setEdicao({ modo: "editar", cliente: c })} aria-label={`Editar ${c.nome}`}>
                      Editar
                    </Botao>
                    <Botao variante="fantasma" tamanho="sm" className="text-red-700 hover:bg-red-50" onClick={() => setExcluindo(c)} aria-label={`Excluir ${c.nome}`}>
                      Excluir
                    </Botao>
                  </div>
                </li>
              ))}
            </ul>
            <div className="flex items-center justify-between border-t border-stone-200 px-4 py-3 text-sm text-stone-600">
              <span>
                {dados!.total} {dados!.total === 1 ? "cliente" : "clientes"}
              </span>
              {totalPaginas > 1 && (
                <div className="flex items-center gap-2">
                  <Botao variante="secundario" tamanho="sm" disabled={pagina <= 1} onClick={() => setPagina((p) => p - 1)}>Anterior</Botao>
                  <span aria-live="polite">Página {pagina} de {totalPaginas}</span>
                  <Botao variante="secundario" tamanho="sm" disabled={pagina >= totalPaginas} onClick={() => setPagina((p) => p + 1)}>Próxima</Botao>
                </div>
              )}
            </div>
          </div>
        )}
      </Cartao>

      <Modal aberto={edicao !== null} aoFechar={() => setEdicao(null)} titulo={edicao?.modo === "editar" ? "Editar cliente" : "Novo cliente"}>
        {edicao && (
          <FormularioCliente
            key={edicao.modo === "editar" ? edicao.cliente.id : "novo"}
            cliente={edicao.modo === "editar" ? edicao.cliente : undefined}
            aoCancelar={() => setEdicao(null)}
            aoAbrirExistente={(id) => void abrirExistente(id)}
            aoSalvar={(c) => {
              avisar(edicao.modo === "editar" ? "Cliente atualizado." : `${c.nome} cadastrado.`);
              setEdicao(null);
            }}
          />
        )}
      </Modal>

      <Modal aberto={historico !== null} aoFechar={() => setHistorico(null)} titulo={`Histórico de ${historico?.nome ?? ""}`} largura="max-w-2xl">
        {historico && <HistoricoCliente key={historico.id} cliente={historico} />}
      </Modal>

      <Confirmacao
        aberto={excluindo !== null}
        titulo="Excluir cliente?"
        mensagem={`${excluindo?.nome ?? ""} será removido. Clientes com agendamentos não podem ser excluídos.`}
        rotuloConfirmar="Excluir"
        carregando={excluir.isPending}
        aoConfirmar={() => void confirmarExclusao()}
        aoCancelar={() => setExcluindo(null)}
      />
    </>
  );
}
