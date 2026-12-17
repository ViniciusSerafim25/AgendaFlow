"use client";

import Link from "next/link";
import { useState } from "react";
import { useProfissionais, useServicos } from "@/lib/api/recursos";
import { useUsuario } from "@/lib/api/sessao";
import { Botao } from "@/components/ui/botao";
import { CabecalhoPagina, Cartao } from "@/components/ui/estados";

/** Checklist até a agenda estar pronta para receber agendamentos. O dashboard de verdade chega na etapa 8. */
export function PrimeirosPassos() {
  const usuario = useUsuario();
  const servicos = useServicos();
  const profissionais = useProfissionais();

  const temServico = (servicos.data ?? []).some((s) => s.ativo);
  const ativos = (profissionais.data ?? []).filter((p) => p.ativo);
  const temProfissionalComServico = ativos.some((p) => p.servicoIds.length > 0);
  const carregando = servicos.isPending || profissionais.isPending;

  const passos = [
    { feito: temServico, titulo: "Cadastre seus serviços", texto: "Nome, duração e preço de cada atendimento.", href: "/painel/servicos" },
    { feito: temProfissionalComServico, titulo: "Cadastre quem atende", texto: "E marque os serviços que cada profissional faz.", href: "/painel/profissionais" },
    { feito: ativos.some((p) => p.horarios.length > 0), titulo: "Defina a grade de horários", texto: "Os dias e horários de trabalho de cada profissional.", href: ativos[0] ? `/painel/profissionais/${ativos[0].id}` : "/painel/profissionais" },
  ];

  return (
    <>
      <CabecalhoPagina titulo={`Olá, ${usuario.nome.split(" ")[0]}`} descricao="Alguns passos para deixar sua agenda pronta." />
      <Cartao className="divide-y divide-stone-100">
        {passos.map((passo, i) => (
          <Link key={passo.titulo} href={passo.href} className="flex items-center gap-4 p-4 hover:bg-stone-50 sm:p-5">
            <span
              className={`grid size-8 shrink-0 place-items-center rounded-full text-sm font-semibold ${
                passo.feito ? "bg-marca-700 text-white" : "bg-stone-100 text-stone-600"
              }`}
              aria-hidden="true"
            >
              {passo.feito ? "✓" : i + 1}
            </span>
            <span className="min-w-0 flex-1">
              <span className="block font-medium text-stone-900">
                {passo.titulo}
                {passo.feito && !carregando && <span className="sr-only"> (feito)</span>}
              </span>
              <span className="block text-sm text-stone-600">{passo.texto}</span>
            </span>
            <span className="text-stone-400" aria-hidden="true">→</span>
          </Link>
        ))}
      </Cartao>
      <LinkDaPaginaPublica slug={usuario.empresa.slug} />
    </>
  );
}

/** Endereço que a empresa manda para os clientes agendarem sozinhos. */
function LinkDaPaginaPublica({ slug }: { slug: string }) {
  const [copiado, setCopiado] = useState(false);
  const caminho = `/empresa/${slug}`;
  const endereco = `${window.location.origin}${caminho}`; // o painel só renderiza no navegador

  return (
    <Cartao className="mt-6 p-4 sm:p-5">
      <p className="font-medium text-stone-900">Sua página de agendamento</p>
      <p className="mt-1 text-sm text-stone-600">Mande este link para os clientes marcarem sozinhos, a qualquer hora.</p>
      <div className="mt-3 flex flex-col gap-2 sm:flex-row">
        <input readOnly value={endereco} aria-label="Endereço da página de agendamento" onFocus={(e) => e.target.select()}
          className="h-10 min-w-0 flex-1 rounded-lg border border-stone-300 bg-stone-50 px-3 text-sm text-stone-700" />
        <div className="flex gap-2">
          <Botao variante="secundario" onClick={async () => { await navigator.clipboard.writeText(endereco); setCopiado(true); }}>
            {copiado ? "Copiado" : "Copiar link"}
          </Botao>
          <a href={caminho} target="_blank" rel="noreferrer"
            className="inline-flex h-10 items-center rounded-lg px-4 text-sm font-medium text-marca-700 hover:bg-marca-50">Abrir</a>
        </div>
      </div>
    </Cartao>
  );
}
