"use client";

import { useState, type ReactNode } from "react";
import { dataDe, dataPorExtenso, horaDe, minutosDe } from "@/lib/agenda";
import { ErroApi } from "@/lib/api/cliente";
import { useMudarAgendamento, useRemarcar, type AcaoAgendamento } from "@/lib/api/recursos";
import type { Agendamento, ProfissionalDetalhe } from "@/lib/api/tipos";
import { formatarMoeda, formatarTelefone, soDigitos } from "@/lib/formatos";
import { mensagemComCampos } from "@/lib/formularios";
import { useAvisos } from "@/components/ui/avisos";
import { Botao } from "@/components/ui/botao";
import { AreaTexto, CampoTexto, ErroFormulario, Selecao } from "@/components/ui/campos";
import { SeletorHorario, type Escolha } from "./seletor-horario";
import { SeloStatus, emAberto } from "./status";
import { useAgora } from "./use-agora";

type Modo = "ver" | "remarcar" | "cancelar";

const AVISO_ACAO: Record<AcaoAgendamento, string> = {
  confirmar: "Agendamento confirmado.",
  concluir: "Atendimento concluído.",
  falta: "Falta registrada.",
  cancelar: "Agendamento cancelado. O horário ficou livre.",
};

/** 409 de versão: alguém mexeu antes. A lista é recarregada e a tela mostra o estado novo. */
function mensagemDaFalha(falha: unknown) {
  if (falha instanceof ErroApi && falha.status === 409 && /alterad|versão/i.test(falha.detalhe ?? ""))
    return "Este agendamento foi alterado por outra pessoa. Os dados foram atualizados; confira e tente de novo.";
  return mensagemComCampos(falha);
}

export function DetalheAgendamento({ agendamento: a, profissionais, aoFechar }: {
  agendamento: Agendamento;
  profissionais: ProfissionalDetalhe[];
  aoFechar: () => void;
}) {
  const [modo, setModo] = useState<Modo>("ver");
  const [erro, setErro] = useState<string | null>(null);
  const mudar = useMudarAgendamento();
  const avisar = useAvisos();
  const agora = useAgora();

  const comecou = `${agora.data}T${horaDe(agora.minutos)}` >= a.inicio.slice(0, 16);

  async function executar(acao: AcaoAgendamento, motivo?: string) {
    setErro(null);
    try {
      await mudar.mutateAsync({ id: a.id, acao, versao: a.versao, motivo });
      avisar(AVISO_ACAO[acao]);
      aoFechar();
    } catch (falha) {
      setErro(mensagemDaFalha(falha));
    }
  }

  if (modo === "remarcar")
    return <Remarcar agendamento={a} profissionais={profissionais} aoVoltar={() => setModo("ver")} aoConcluir={aoFechar} />;
  if (modo === "cancelar")
    return <Cancelar erro={erro} carregando={mudar.isPending} aoVoltar={() => { setErro(null); setModo("ver"); }} aoCancelar={(m) => executar("cancelar", m)} />;

  const telefone = soDigitos(a.clienteTelefone);
  return (
    <div className="space-y-5">
      <ErroFormulario mensagem={erro} />
      <div className="flex flex-wrap items-center gap-2">
        <SeloStatus status={a.status} />
        {a.origem === "PaginaPublica" && <span className="text-xs text-stone-500">Marcado pela página pública</span>}
      </div>

      <dl className="grid gap-x-6 gap-y-3 text-sm sm:grid-cols-2">
        <Item rotulo="Cliente">
          {a.clienteNome}
          <a href={`tel:${telefone}`} className="block text-marca-700 underline-offset-2 hover:underline">{formatarTelefone(a.clienteTelefone)}</a>
        </Item>
        <Item rotulo="Serviço">{a.servicoNome} · {formatarMoeda(a.preco)}</Item>
        <Item rotulo="Quando">
          <span className="block first-letter:uppercase">{dataPorExtenso(dataDe(a.inicio))}</span>
          <span className="block">
            {horaDe(minutosDe(a.inicio))} às {horaDe(minutosDe(a.fim))}
            {a.ocupadoAte !== a.fim && <span className="text-stone-500"> (agenda livre às {horaDe(minutosDe(a.ocupadoAte))})</span>}
          </span>
        </Item>
        <Item rotulo="Profissional">{a.profissionalNome}</Item>
        {a.observacoes && <Item rotulo="Observações" largo>{a.observacoes}</Item>}
        {a.motivoCancelamento && <Item rotulo="Motivo do cancelamento" largo>{a.motivoCancelamento}</Item>}
      </dl>

      {emAberto(a.status) && (
        <div className="flex flex-wrap justify-end gap-2 border-t border-stone-200 pt-4">
          <Botao variante="fantasma" className="text-red-700" onClick={() => setModo("cancelar")}>Cancelar agendamento</Botao>
          <Botao variante="secundario" onClick={() => setModo("remarcar")}>Remarcar</Botao>
          {a.status === "Pendente" && <Botao carregando={mudar.isPending} onClick={() => executar("confirmar")}>Confirmar</Botao>}
          {a.status === "Confirmado" && (
            comecou ? (
              <>
                <Botao variante="secundario" carregando={mudar.isPending} onClick={() => executar("falta")}>Faltou</Botao>
                <Botao carregando={mudar.isPending} onClick={() => executar("concluir")}>Concluir</Botao>
              </>
            ) : (
              <p className="w-full text-right text-xs text-stone-500">Concluir e registrar falta ficam disponíveis a partir do horário marcado.</p>
            )
          )}
        </div>
      )}
    </div>
  );
}

function Item({ rotulo, largo, children }: { rotulo: string; largo?: boolean; children: ReactNode }) {
  return (
    <div className={largo ? "sm:col-span-2" : ""}>
      <dt className="text-xs text-stone-500">{rotulo}</dt>
      <dd className="mt-0.5 text-stone-900">{children}</dd>
    </div>
  );
}

function Cancelar({ erro, carregando, aoVoltar, aoCancelar }: {
  erro: string | null;
  carregando: boolean;
  aoVoltar: () => void;
  aoCancelar: (motivo: string) => void;
}) {
  const [motivo, setMotivo] = useState("");
  return (
    <form className="space-y-4" onSubmit={(e) => { e.preventDefault(); aoCancelar(motivo.trim()); }}>
      <ErroFormulario mensagem={erro} />
      <p className="text-sm text-stone-700">O horário fica livre para outro cliente. O agendamento continua no histórico como cancelado.</p>
      <AreaTexto rotulo="Motivo" opcional autoFocus maxLength={300} value={motivo} onChange={(e) => setMotivo(e.target.value)} />
      <div className="flex justify-end gap-2">
        <Botao variante="secundario" onClick={aoVoltar}>Voltar</Botao>
        <Botao type="submit" variante="perigo" carregando={carregando}>Cancelar agendamento</Botao>
      </div>
    </form>
  );
}

/** Novo horário e/ou outro profissional. Duração e preço ficam os mesmos do agendamento. */
function Remarcar({ agendamento: a, profissionais, aoVoltar, aoConcluir }: {
  agendamento: Agendamento;
  profissionais: ProfissionalDetalhe[];
  aoVoltar: () => void;
  aoConcluir: () => void;
}) {
  const remarcar = useRemarcar();
  const avisar = useAvisos();
  const [data, setData] = useState(dataDe(a.inicio));
  const [profissionalId, setProfissionalId] = useState(a.profissionalId);
  const [escolha, setEscolha] = useState<Escolha | null>(null);
  const [livre, setLivre] = useState(false);
  const [hora, setHora] = useState(horaDe(minutosDe(a.inicio)));
  const [erro, setErro] = useState<string | null>(null);

  const opcoes = profissionais.filter((p) => (p.ativo && p.servicoIds.includes(a.servicoId)) || p.id === a.profissionalId);

  async function enviar(e: React.FormEvent) {
    e.preventDefault();
    setErro(null);
    const destino = livre ? { profissionalId, hora } : escolha;
    if (!destino?.hora) return setErro("Escolha o novo horário.");
    try {
      await remarcar.mutateAsync({
        id: a.id,
        dados: { profissionalId: destino.profissionalId, inicio: `${data}T${destino.hora}`, versao: a.versao, encaixe: livre },
      });
      avisar("Agendamento remarcado.");
      aoConcluir();
    } catch (falha) {
      setEscolha(null);
      setErro(mensagemDaFalha(falha));
    }
  }

  return (
    <form onSubmit={enviar} noValidate className="space-y-4">
      <ErroFormulario mensagem={erro} />
      <p className="text-sm text-stone-700">
        {a.clienteNome} · {a.servicoNome}. Hoje: {dataPorExtenso(dataDe(a.inicio))}, {horaDe(minutosDe(a.inicio))}.
      </p>
      <div className="grid gap-4 sm:grid-cols-2">
        <CampoTexto rotulo="Nova data" type="date" value={data} onChange={(e) => { if (e.target.value) { setData(e.target.value); setEscolha(null); } }} />
        <Selecao rotulo="Profissional" value={profissionalId} onChange={(e) => { setProfissionalId(e.target.value); setEscolha(null); }}>
          {opcoes.map((p) => <option key={p.id} value={p.id}>{p.nome}</option>)}
        </Selecao>
      </div>
      <label className="flex items-center gap-2 text-sm text-stone-700">
        <input type="checkbox" className="size-4 accent-marca-700" checked={livre} onChange={(e) => setLivre(e.target.checked)} />
        Digitar o horário (encaixe ou ajuste de poucos minutos)
      </label>
      {livre ? (
        <CampoTexto rotulo="Nova hora" type="time" step={300} value={hora} onChange={(e) => setHora(e.target.value)}
          dica="Ignora a grade, mas não marca por cima de outro agendamento ou bloqueio." />
      ) : (
        <SeletorHorario servicoId={a.servicoId} data={data} profissionalId={profissionalId} escolha={escolha} aoEscolher={setEscolha} />
      )}
      <div className="flex justify-end gap-2 pt-2">
        <Botao variante="secundario" onClick={aoVoltar}>Voltar</Botao>
        <Botao type="submit" carregando={remarcar.isPending}>Remarcar</Botao>
      </div>
    </form>
  );
}
