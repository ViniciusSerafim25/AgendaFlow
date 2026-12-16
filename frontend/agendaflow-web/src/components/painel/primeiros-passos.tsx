"use client";

import Link from "next/link";
import { useProfissionais, useServicos } from "@/lib/api/recursos";
import { useUsuario } from "@/lib/api/sessao";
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
    { feito: false, titulo: "Defina a grade de horários", texto: "Os dias e horários de trabalho de cada profissional.", href: ativos[0] ? `/painel/profissionais/${ativos[0].id}` : "/painel/profissionais" },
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
      <p className="mt-6 text-sm text-stone-500">
        Página pública de agendamento: <span className="font-medium text-stone-700">/empresa/{usuario.empresa.slug}</span> (em breve).
      </p>
    </>
  );
}
