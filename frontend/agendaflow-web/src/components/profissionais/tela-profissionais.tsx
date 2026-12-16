"use client";

import Link from "next/link";
import { useRouter } from "next/navigation";
import { useState } from "react";
import { useProfissionais, useServicos } from "@/lib/api/recursos";
import { useUsuario } from "@/lib/api/sessao";
import { formatarTelefone } from "@/lib/formatos";
import { useAvisos } from "@/components/ui/avisos";
import { Botao } from "@/components/ui/botao";
import { CabecalhoPagina, Carregando, Cartao, ErroAoCarregar, Selo, Vazio } from "@/components/ui/estados";
import { Modal } from "@/components/ui/modal";
import { FormularioProfissional } from "./formulario-profissional";

export function TelaProfissionais() {
  const ehDono = useUsuario().papel === "Dono";
  const consulta = useProfissionais();
  const servicos = useServicos();
  const router = useRouter();
  const avisar = useAvisos();
  const [novo, setNovo] = useState(false);

  const nomeServico = new Map((servicos.data ?? []).map((s) => [s.id, s.nome]));
  const lista = consulta.data ?? [];

  return (
    <>
      <CabecalhoPagina titulo="Profissionais" descricao="Quem atende, os serviços que faz e os horários de trabalho.">
        {ehDono && <Botao onClick={() => setNovo(true)}>Novo profissional</Botao>}
      </CabecalhoPagina>

      <Cartao>
        {consulta.isPending ? (
          <Carregando />
        ) : consulta.isError ? (
          <ErroAoCarregar erro={consulta.error} tentarDeNovo={() => void consulta.refetch()} />
        ) : lista.length === 0 ? (
          <Vazio titulo="Nenhum profissional cadastrado.">{ehDono ? "Cadastre quem vai atender, mesmo que seja só você." : "Peça ao dono para cadastrar."}</Vazio>
        ) : (
          <ul className="divide-y divide-stone-100" aria-label="Profissionais">
            {lista.map((p) => {
              const nomes = p.servicoIds.map((id) => nomeServico.get(id)).filter(Boolean);
              return (
                <li key={p.id}>
                  <Link href={`/painel/profissionais/${p.id}`} className="flex items-center gap-4 px-4 py-3 hover:bg-stone-50">
                    <span className="grid size-10 shrink-0 place-items-center rounded-full bg-marca-100 font-semibold text-marca-800" aria-hidden="true">
                      {p.nome.charAt(0).toUpperCase()}
                    </span>
                    <span className="min-w-0 flex-1">
                      <span className="flex items-center gap-2 font-medium text-stone-900">
                        <span className="truncate">{p.nome}</span>
                        {!p.ativo && <Selo ativo={false}>Inativo</Selo>}
                      </span>
                      <span className="block truncate text-sm text-stone-600">
                        {nomes.length ? nomes.join(", ") : "Nenhum serviço marcado"}
                        {p.telefone && <> · {formatarTelefone(p.telefone)}</>}
                      </span>
                    </span>
                    <span className="text-stone-400" aria-hidden="true">→</span>
                  </Link>
                </li>
              );
            })}
          </ul>
        )}
      </Cartao>

      <Modal aberto={novo} aoFechar={() => setNovo(false)} titulo="Novo profissional" descricao="Depois você marca os serviços e a grade de horários.">
        {novo && (
          <FormularioProfissional
            aoCancelar={() => setNovo(false)}
            rotuloSalvar="Cadastrar e configurar"
            aoSalvar={(p) => {
              setNovo(false);
              avisar(`${p.nome} cadastrado.`);
              router.push(`/painel/profissionais/${p.id}`);
            }}
          />
        )}
      </Modal>
    </>
  );
}
