"use client";

import Link from "next/link";
import { useParams } from "next/navigation";
import { useState } from "react";
import { mensagemDoErro } from "@/lib/api/cliente";
import { useAtivarProfissional, useDefinirHorarios, useDefinirServicos, useProfissional, useServicos } from "@/lib/api/recursos";
import { useUsuario } from "@/lib/api/sessao";
import type { ProfissionalDetalhe } from "@/lib/api/tipos";
import { formatarDuracao, formatarTelefone } from "@/lib/formatos";
import { daApi, paraApi } from "@/lib/grade";
import { useAvisos } from "@/components/ui/avisos";
import { Botao } from "@/components/ui/botao";
import { ErroFormulario } from "@/components/ui/campos";
import { Carregando, Cartao, ErroAoCarregar, Selo } from "@/components/ui/estados";
import { EditorGrade } from "./editor-grade";
import { FormularioProfissional } from "./formulario-profissional";

function Secao({ titulo, descricao, children }: { titulo: string; descricao?: string; children: React.ReactNode }) {
  return (
    <Cartao className="p-5 sm:p-6">
      <h2 className="font-semibold text-stone-900">{titulo}</h2>
      {descricao && <p className="mt-1 text-sm text-stone-600">{descricao}</p>}
      <div className="mt-5">{children}</div>
    </Cartao>
  );
}

export function DetalheProfissional() {
  const { id } = useParams<{ id: string }>();
  const consulta = useProfissional(id);

  return (
    <>
      <Link href="/painel/profissionais" className="mb-4 inline-block text-sm font-medium text-stone-600 hover:text-stone-900">← Profissionais</Link>
      {consulta.isPending ? (
        <Cartao><Carregando linhas={6} /></Cartao>
      ) : consulta.isError ? (
        <Cartao><ErroAoCarregar erro={consulta.error} tentarDeNovo={() => void consulta.refetch()} /></Cartao>
      ) : (
        <Conteudo profissional={consulta.data} />
      )}
    </>
  );
}

function Conteudo({ profissional: p }: { profissional: ProfissionalDetalhe }) {
  const ehDono = useUsuario().papel === "Dono";
  const avisar = useAvisos();
  const ativar = useAtivarProfissional();
  const definirHorarios = useDefinirHorarios(p.id);

  async function alternarAtivo() {
    try {
      await ativar.mutateAsync({ id: p.id, ativo: !p.ativo });
      avisar(p.ativo ? `${p.nome} desativado.` : `${p.nome} reativado.`);
    } catch (erro) {
      avisar(mensagemDoErro(erro), "erro");
    }
  }

  return (
    <div className="space-y-6">
      <div className="flex flex-col gap-3 sm:flex-row sm:items-center sm:justify-between">
        <div>
          <h1 className="flex items-center gap-3 text-2xl font-semibold tracking-tight text-stone-900">
            {p.nome}
            <Selo ativo={p.ativo}>{p.ativo ? "Ativo" : "Inativo"}</Selo>
          </h1>
          {!p.ativo && <p className="mt-1 text-sm text-stone-600">Não recebe novos agendamentos. O histórico continua.</p>}
        </div>
        {ehDono && (
          <Botao variante="secundario" carregando={ativar.isPending} onClick={() => void alternarAtivo()}>
            {p.ativo ? "Desativar" : "Reativar"}
          </Botao>
        )}
      </div>

      <Secao titulo="Dados">
        {ehDono ? (
          <FormularioProfissional key={p.id} profissional={p} aoSalvar={() => avisar("Dados salvos.")} />
        ) : (
          <dl className="grid gap-3 text-sm sm:grid-cols-2">
            <div><dt className="text-stone-500">E-mail</dt><dd className="text-stone-900">{p.email ?? "—"}</dd></div>
            <div><dt className="text-stone-500">Telefone</dt><dd className="text-stone-900">{p.telefone ? formatarTelefone(p.telefone) : "—"}</dd></div>
          </dl>
        )}
      </Secao>

      <Secao titulo="Serviços que faz" descricao="Só aparecem para agendamento com este profissional os serviços marcados.">
        <ServicosDoProfissional key={p.servicoIds.join()} profissional={p} somenteLeitura={!ehDono} />
      </Secao>

      <Secao titulo="Horários de trabalho" descricao="Horário local da empresa. Para o almoço, use duas faixas no mesmo dia (ex.: 08:00–12:00 e 13:00–18:00).">
        <EditorGrade
          key={JSON.stringify(p.horarios)}
          inicial={daApi(p.horarios)}
          somenteLeitura={!ehDono}
          aoSalvar={async (grade) => {
            try {
              await definirHorarios.mutateAsync(paraApi(grade));
              avisar("Grade salva.");
              return null;
            } catch (erro) {
              return mensagemDoErro(erro);
            }
          }}
        />
      </Secao>
    </div>
  );
}

function ServicosDoProfissional({ profissional, somenteLeitura }: { profissional: ProfissionalDetalhe; somenteLeitura: boolean }) {
  const servicos = useServicos();
  const definir = useDefinirServicos(profissional.id);
  const avisar = useAvisos();
  const [marcados, setMarcados] = useState(() => new Set(profissional.servicoIds));
  const [erro, setErro] = useState<string | null>(null);

  const alterado =
    marcados.size !== profissional.servicoIds.length || profissional.servicoIds.some((id) => !marcados.has(id));
  // Inativos só aparecem se já estiverem marcados (para poder desmarcar).
  const opcoes = (servicos.data ?? []).filter((s) => s.ativo || marcados.has(s.id));

  if (servicos.isPending) return <Carregando linhas={2} />;
  if (servicos.isError) return <ErroAoCarregar erro={servicos.error} tentarDeNovo={() => void servicos.refetch()} />;
  if (opcoes.length === 0)
    return (
      <p className="text-sm text-stone-600">
        Nenhum serviço cadastrado ainda.{" "}
        {!somenteLeitura && <Link href="/painel/servicos" className="font-medium text-marca-700 hover:underline">Cadastrar serviços</Link>}
      </p>
    );

  async function salvar() {
    setErro(null);
    try {
      await definir.mutateAsync([...marcados]);
      avisar("Serviços salvos.");
    } catch (e) {
      setErro(mensagemDoErro(e));
    }
  }

  return (
    <div className="space-y-4">
      <fieldset>
        <legend className="sr-only">Serviços</legend>
        <div className="grid gap-2 sm:grid-cols-2">
          {opcoes.map((s) => (
            <label key={s.id} className="flex cursor-pointer items-center gap-3 rounded-lg border border-stone-200 px-3 py-2.5 has-checked:border-marca-600 has-checked:bg-marca-50 has-disabled:cursor-default">
              <input
                type="checkbox"
                className="size-4 accent-marca-700"
                checked={marcados.has(s.id)}
                disabled={somenteLeitura}
                onChange={(e) => {
                  const novo = new Set(marcados);
                  if (e.target.checked) novo.add(s.id);
                  else novo.delete(s.id);
                  setMarcados(novo);
                }}
              />
              <span className="min-w-0 flex-1 text-sm">
                <span className="block truncate font-medium text-stone-900">{s.nome}{!s.ativo && " (inativo)"}</span>
                <span className="text-stone-600">{formatarDuracao(s.duracaoMinutos)}</span>
              </span>
            </label>
          ))}
        </div>
      </fieldset>
      <ErroFormulario mensagem={erro} />
      {!somenteLeitura && (
        <div className="flex justify-end gap-2">
          {alterado && <Botao variante="secundario" onClick={() => setMarcados(new Set(profissional.servicoIds))}>Descartar</Botao>}
          <Botao carregando={definir.isPending} disabled={!alterado} onClick={() => void salvar()}>Salvar serviços</Botao>
        </div>
      )}
    </div>
  );
}
