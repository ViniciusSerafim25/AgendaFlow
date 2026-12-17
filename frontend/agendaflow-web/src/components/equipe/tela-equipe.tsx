"use client";

import { useState } from "react";
import { useForm } from "react-hook-form";
import { zodResolver } from "@hookform/resolvers/zod";
import { z } from "zod";
import { mensagemDoErro } from "@/lib/api/cliente";
import { useAtivarMembro, useConvidar, useEquipe, useNovoConvite } from "@/lib/api/recursos";
import type { ConviteCriado, MembroDaEquipe, Papel, SituacaoUsuario } from "@/lib/api/tipos";
import { aplicarErrosDaApi } from "@/lib/formularios";
import { email, nome } from "@/lib/validacoes";
import { useAvisos } from "@/components/ui/avisos";
import { Botao } from "@/components/ui/botao";
import { CampoTexto, ErroFormulario, Selecao } from "@/components/ui/campos";
import { Confirmacao } from "@/components/ui/confirmacao";
import { CabecalhoPagina, Carregando, Cartao, ErroAoCarregar } from "@/components/ui/estados";
import { Modal } from "@/components/ui/modal";

const ROTULO_PAPEL: Record<Papel, string> = { Dono: "Dono", Recepcao: "Recepção" };

const SELO: Record<SituacaoUsuario, { texto: string; cor: string }> = {
  Ativo: { texto: "Ativo", cor: "bg-marca-50 text-marca-800 ring-marca-200" },
  ConvitePendente: { texto: "Convite pendente", cor: "bg-amber-50 text-amber-800 ring-amber-200" },
  Desativado: { texto: "Desativado", cor: "bg-stone-100 text-stone-600 ring-stone-200" },
};

const dataCadastro = new Intl.DateTimeFormat("pt-BR", { day: "2-digit", month: "2-digit", year: "numeric" });

/** Quem usa o painel. O dono convida por link (a pessoa cria a própria senha) e pode cortar o acesso. */
export function TelaEquipe() {
  const consulta = useEquipe();
  const [convidando, setConvidando] = useState(false);
  const [convite, setConvite] = useState<ConviteCriado | null>(null);
  const [desativar, setDesativar] = useState<MembroDaEquipe | null>(null);
  const ativar = useAtivarMembro();
  const novoConvite = useNovoConvite();
  const avisar = useAvisos();

  async function mudarAcesso(m: MembroDaEquipe, ativo: boolean) {
    try {
      await ativar.mutateAsync({ id: m.id, ativo });
      avisar(ativo ? `${m.nome} pode entrar de novo.` : `Acesso de ${m.nome} desativado.`);
      setDesativar(null);
    } catch (erro) {
      avisar(mensagemDoErro(erro), "erro");
    }
  }

  async function gerarLink(m: MembroDaEquipe) {
    try {
      setConvite(await novoConvite.mutateAsync(m.id));
    } catch (erro) {
      avisar(mensagemDoErro(erro), "erro");
    }
  }

  return (
    <>
      <CabecalhoPagina titulo="Equipe" descricao="Quem acessa o painel. A recepção cuida da agenda e dos clientes; só o dono vê números e configurações.">
        <Botao onClick={() => setConvidando(true)}>Convidar pessoa</Botao>
      </CabecalhoPagina>

      <Cartao>
        {consulta.isPending ? (
          <Carregando linhas={3} />
        ) : consulta.isError ? (
          <ErroAoCarregar erro={consulta.error} tentarDeNovo={() => void consulta.refetch()} />
        ) : (
          <ul className="divide-y divide-stone-100">
            {consulta.data.map((m) => (
              <li key={m.id} className="flex flex-wrap items-center gap-x-4 gap-y-2 px-4 py-3 sm:px-5">
                <div className="min-w-0 flex-1">
                  <p className={`truncate font-medium ${m.situacao === "Desativado" ? "text-stone-500" : "text-stone-900"}`}>
                    {m.nome}{m.ehVoce && <span className="font-normal text-stone-500"> (você)</span>}
                  </p>
                  <p className="truncate text-sm text-stone-600">
                    {m.email} · {ROTULO_PAPEL[m.papel]} · desde {dataCadastro.format(new Date(m.criadoEm))}
                  </p>
                </div>
                <span className={`inline-flex items-center rounded-full px-2 py-0.5 text-xs font-medium ring-1 ${SELO[m.situacao].cor}`}>
                  {SELO[m.situacao].texto}
                </span>
                {!m.ehVoce && (
                  <div className="flex gap-2">
                    {m.situacao === "ConvitePendente" && (
                      <Botao variante="secundario" tamanho="sm" carregando={novoConvite.isPending && novoConvite.variables === m.id}
                        onClick={() => void gerarLink(m)} aria-label={`Gerar novo link de convite para ${m.nome}`}>
                        Novo link
                      </Botao>
                    )}
                    {m.situacao === "Desativado" ? (
                      <Botao variante="secundario" tamanho="sm" carregando={ativar.isPending && ativar.variables?.id === m.id}
                        onClick={() => void mudarAcesso(m, true)} aria-label={`Reativar ${m.nome}`}>
                        Reativar
                      </Botao>
                    ) : (
                      <Botao variante="fantasma" tamanho="sm" onClick={() => setDesativar(m)} aria-label={`Desativar ${m.nome}`}>
                        Desativar
                      </Botao>
                    )}
                  </div>
                )}
              </li>
            ))}
          </ul>
        )}
      </Cartao>

      <Modal aberto={convidando} aoFechar={() => setConvidando(false)} titulo="Convidar pessoa"
        descricao="Ela recebe um link para criar a própria senha. Você não precisa saber a senha de ninguém.">
        {convidando && (
          <FormularioConvite
            aoConvidar={(c) => { setConvidando(false); setConvite(c); }}
            aoCancelar={() => setConvidando(false)}
          />
        )}
      </Modal>

      <Modal aberto={!!convite} aoFechar={() => setConvite(null)} titulo="Link de convite">
        {convite && <LinkDoConvite convite={convite} aoFechar={() => setConvite(null)} />}
      </Modal>

      <Confirmacao
        aberto={!!desativar}
        titulo={`Desativar ${desativar?.nome ?? ""}?`}
        mensagem="A pessoa sai do painel na hora (em todos os aparelhos) e não consegue mais entrar. O histórico continua. Você pode reativar depois."
        rotuloConfirmar="Desativar acesso"
        carregando={ativar.isPending}
        aoConfirmar={() => desativar && void mudarAcesso(desativar, false)}
        aoCancelar={() => setDesativar(null)}
      />
    </>
  );
}

const esquema = z.object({ nome: nome(120), email, papel: z.enum(["Recepcao", "Dono"]) });
type Dados = z.infer<typeof esquema>;

function FormularioConvite({ aoConvidar, aoCancelar }: { aoConvidar: (c: ConviteCriado) => void; aoCancelar: () => void }) {
  const convidar = useConvidar();
  const [erroGeral, setErroGeral] = useState<string | null>(null);
  const { register, handleSubmit, setError, formState: { errors, isSubmitting } } = useForm<Dados>({
    resolver: zodResolver(esquema),
    defaultValues: { nome: "", email: "", papel: "Recepcao" },
  });

  const enviar = handleSubmit(async (d) => {
    setErroGeral(null);
    try {
      aoConvidar(await convidar.mutateAsync(d));
    } catch (erro) {
      setErroGeral(aplicarErrosDaApi(erro, setError, ["nome", "email", "papel"]));
    }
  });

  return (
    <form onSubmit={enviar} noValidate className="space-y-4">
      <ErroFormulario mensagem={erroGeral} />
      <CampoTexto rotulo="Nome" autoFocus erro={errors.nome?.message} {...register("nome")} />
      <CampoTexto rotulo="E-mail" type="email" autoComplete="off" dica="É com ele que a pessoa vai entrar." erro={errors.email?.message} {...register("email")} />
      <Selecao rotulo="Papel" erro={errors.papel?.message} dica="Dono vê o faturamento, a equipe e as configurações." {...register("papel")}>
        <option value="Recepcao">Recepção: agenda e clientes</option>
        <option value="Dono">Dono: acesso completo</option>
      </Selecao>
      <div className="flex justify-end gap-2 pt-2">
        <Botao variante="secundario" onClick={aoCancelar}>Cancelar</Botao>
        <Botao type="submit" carregando={isSubmitting}>Criar convite</Botao>
      </div>
    </form>
  );
}

const validade = new Intl.DateTimeFormat("pt-BR", { day: "2-digit", month: "2-digit", hour: "2-digit", minute: "2-digit" });

function LinkDoConvite({ convite, aoFechar }: { convite: ConviteCriado; aoFechar: () => void }) {
  const [copiado, setCopiado] = useState(false);
  return (
    <div className="space-y-4">
      <p className="text-sm text-stone-700">
        Mande este link para <span className="font-medium">{convite.membro.nome}</span> (por WhatsApp, por exemplo).
        Ele vale até {validade.format(new Date(convite.expiraEm))} e serve uma única vez.
      </p>
      <div className="flex flex-col gap-2 sm:flex-row">
        <input readOnly value={convite.link} aria-label="Link de convite" onFocus={(e) => e.target.select()}
          className="h-10 min-w-0 flex-1 rounded-lg border border-stone-300 bg-stone-50 px-3 text-sm text-stone-700" />
        <Botao variante="secundario" onClick={async () => { await navigator.clipboard.writeText(convite.link); setCopiado(true); }}>
          {copiado ? "Copiado" : "Copiar link"}
        </Botao>
      </div>
      <p className="text-sm text-stone-500">Perdeu o link? Use “Novo link” na lista: o anterior deixa de valer.</p>
      <div className="flex justify-end">
        <Botao onClick={aoFechar}>Pronto</Botao>
      </div>
    </div>
  );
}
