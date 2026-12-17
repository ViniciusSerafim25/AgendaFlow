"use client";

import Link from "next/link";
import { useDeferredValue, useState } from "react";
import { horaDe, type Data } from "@/lib/agenda";
import { useClientes, useMarcar, useServicos } from "@/lib/api/recursos";
import type { Agendamento, Cliente, ProfissionalDetalhe } from "@/lib/api/tipos";
import { formatarDuracao, formatarMoeda, formatarTelefone } from "@/lib/formatos";
import { mensagemComCampos } from "@/lib/formularios";
import { Botao, Girando } from "@/components/ui/botao";
import { AreaTexto, CampoTexto, ErroFormulario, Selecao } from "@/components/ui/campos";
import { SeletorHorario, useHorarioLivre, type Escolha } from "./seletor-horario";

export interface InicioNovo { data: Data; minutos?: number; profissionalId?: string | null }

/**
 * Novo agendamento pelo painel: cliente, serviço, profissional e um horário livre (da API).
 * "Encaixe" libera digitar qualquer horário fora da grade; a API ainda recusa se estiver ocupado ou bloqueado.
 */
export function NovoAgendamento({ inicio, profissionais, aoMarcar, aoCancelar }: {
  inicio: InicioNovo;
  profissionais: ProfissionalDetalhe[];
  aoMarcar: (a: Agendamento) => void;
  aoCancelar: () => void;
}) {
  const servicos = (useServicos().data ?? []).filter((s) => s.ativo);
  const marcar = useMarcar();

  const [cliente, setCliente] = useState<Cliente | null>(null);
  const [servicoEscolhido, setServicoId] = useState("");
  const [profissionalId, setProfissionalId] = useState(inicio.profissionalId ?? "");
  const [data, setData] = useState(inicio.data);
  const [escolha, setEscolha] = useState<Escolha | null>(null);
  // Horário clicado na grade: vira a escolha se estiver livre para quem foi clicado.
  const [sugestao, setSugestao] = useState<string | null>(inicio.minutos === undefined ? null : horaDe(inicio.minutos));
  const [encaixe, setEncaixe] = useState(false);
  const [horaEncaixe, setHoraEncaixe] = useState(sugestao ?? "");
  const [observacoes, setObservacoes] = useState("");
  const [erro, setErro] = useState<string | null>(null);

  const servicoId = servicoEscolhido || servicos[0]?.id || "";
  const servico = servicos.find((s) => s.id === servicoId);
  const fazemOServico = profissionais.filter((p) => p.ativo && p.servicoIds.includes(servicoId));
  // O profissional da coluna clicada pode não fazer o serviço escolhido: aí vale "qualquer um".
  const profissional = fazemOServico.some((p) => p.id === profissionalId) ? profissionalId : "";

  const sugerida = sugestao && profissional ? { profissionalId: profissional, hora: sugestao } : null;
  const sugeridaLivre = useHorarioLivre(servicoId, data, sugerida);
  const escolhaAtual = escolha ?? (sugeridaLivre ? sugerida : null);

  /** Trocar serviço, data ou profissional invalida o horário escolhido. */
  function mudou(acao: () => void) {
    acao();
    setEscolha(null);
    setSugestao(null);
    setErro(null);
  }

  const horaFinal = encaixe ? horaEncaixe : escolhaAtual?.hora;
  const profissionalFinal = encaixe ? profissional : escolhaAtual?.profissionalId;

  async function enviar(e: React.FormEvent) {
    e.preventDefault();
    setErro(null);
    if (!cliente) return setErro("Escolha o cliente.");
    if (!servicoId) return setErro("Escolha o serviço.");
    if (!profissionalFinal) return setErro(encaixe ? "Escolha o profissional do encaixe." : "Escolha um horário.");
    if (!horaFinal) return setErro("Escolha o horário.");
    try {
      aoMarcar(await marcar.mutateAsync({
        clienteId: cliente.id,
        servicoId,
        profissionalId: profissionalFinal,
        inicio: `${data}T${horaFinal}`,
        observacoes: observacoes.trim() || null,
        encaixe,
      }));
    } catch (falha) {
      setEscolha(null);
      setSugestao(null);
      setErro(mensagemComCampos(falha));
    }
  }

  return (
    <form onSubmit={enviar} noValidate className="space-y-4">
      <ErroFormulario mensagem={erro} />

      <EscolhaCliente cliente={cliente} aoEscolher={setCliente} />

      <div className="grid gap-4 sm:grid-cols-2">
        <Selecao rotulo="Serviço" value={servicoId} onChange={(e) => mudou(() => setServicoId(e.target.value))}
          dica={servico ? `${formatarDuracao(servico.duracaoMinutos)} · ${formatarMoeda(servico.preco)}` : undefined}>
          {servicos.length === 0 && <option value="">Nenhum serviço ativo</option>}
          {servicos.map((s) => <option key={s.id} value={s.id}>{s.nome}</option>)}
        </Selecao>
        <CampoTexto rotulo="Data" type="date" value={data} required onChange={(e) => e.target.value && mudou(() => setData(e.target.value))} />
      </div>

      <Selecao rotulo="Profissional" value={profissional} onChange={(e) => mudou(() => setProfissionalId(e.target.value))}>
        <option value="">{encaixe ? "Escolha o profissional" : "Qualquer profissional"}</option>
        {fazemOServico.map((p) => <option key={p.id} value={p.id}>{p.nome}</option>)}
      </Selecao>

      <div className="space-y-2">
        <div className="flex flex-wrap items-center justify-between gap-2">
          <span className="text-sm font-medium text-stone-800">Horário</span>
          <label className="flex items-center gap-2 text-sm text-stone-700">
            <input type="checkbox" className="size-4 accent-marca-700" checked={encaixe} onChange={(e) => { setEncaixe(e.target.checked); setErro(null); }} />
            Encaixe (fora do expediente)
          </label>
        </div>
        {encaixe ? (
          <CampoTexto
            rotulo="Hora do encaixe"
            type="time"
            step={300}
            value={horaEncaixe}
            onChange={(e) => setHoraEncaixe(e.target.value)}
            dica="Ignora a grade de horários, mas não marca por cima de outro agendamento ou de um bloqueio."
          />
        ) : (
          <>
            {sugestao && profissional && !sugeridaLivre && !escolha && (
              <p className="text-sm text-amber-800">{sugestao} não está livre para este serviço. Escolha outro horário ou use o encaixe.</p>
            )}
            <SeletorHorario servicoId={servicoId} data={data} profissionalId={profissional} escolha={escolhaAtual} aoEscolher={setEscolha} />
          </>
        )}
      </div>

      <AreaTexto rotulo="Observações" opcional value={observacoes} maxLength={500} onChange={(e) => setObservacoes(e.target.value)} />

      <div className="flex justify-end gap-2 pt-2">
        <Botao variante="secundario" onClick={aoCancelar}>Cancelar</Botao>
        <Botao type="submit" carregando={marcar.isPending}>Marcar</Botao>
      </div>
    </form>
  );
}

/** Busca de cliente por nome ou telefone; o cadastro fica na tela de clientes. */
function EscolhaCliente({ cliente, aoEscolher }: { cliente: Cliente | null; aoEscolher: (c: Cliente | null) => void }) {
  const [busca, setBusca] = useState("");
  const buscaAdiada = useDeferredValue(busca);
  const consulta = useClientes(buscaAdiada, 1, 6);

  if (cliente) {
    return (
      <div className="flex items-center justify-between gap-3 rounded-lg border border-stone-200 bg-stone-50 px-3 py-2">
        <div>
          <p className="text-xs text-stone-500">Cliente</p>
          <p className="font-medium text-stone-900">{cliente.nome}</p>
          <p className="text-sm text-stone-600">{formatarTelefone(cliente.telefone)}</p>
        </div>
        <Botao variante="fantasma" tamanho="sm" onClick={() => aoEscolher(null)}>Trocar</Botao>
      </div>
    );
  }

  const itens = consulta.data?.itens ?? [];
  return (
    <div className="space-y-2">
      <CampoTexto rotulo="Cliente" type="search" placeholder="Buscar por nome ou telefone" autoFocus value={busca} onChange={(e) => setBusca(e.target.value)} />
      <div className="rounded-lg border border-stone-200">
        {consulta.isPending ? (
          <p className="flex items-center gap-2 px-3 py-2 text-sm text-stone-500"><Girando /> Buscando…</p>
        ) : itens.length === 0 ? (
          <p className="px-3 py-2 text-sm text-stone-600">
            Nenhum cliente encontrado. <Link href="/painel/clientes" className="font-medium text-marca-700 underline">Cadastrar na tela de clientes</Link>
          </p>
        ) : (
          <ul className="divide-y divide-stone-100" aria-label="Clientes encontrados">
            {itens.map((c) => (
              <li key={c.id}>
                <button type="button" onClick={() => aoEscolher(c)} className="flex w-full items-center justify-between gap-3 px-3 py-2 text-left text-sm hover:bg-stone-50">
                  <span className="font-medium text-stone-900">{c.nome}</span>
                  <span className="text-stone-500">{formatarTelefone(c.telefone)}</span>
                </button>
              </li>
            ))}
          </ul>
        )}
      </div>
    </div>
  );
}
