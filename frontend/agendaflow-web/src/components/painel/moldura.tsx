"use client";

import Link from "next/link";
import { usePathname } from "next/navigation";
import { Suspense, useLayoutEffect, useState, type ReactNode } from "react";
import { useSessao } from "@/lib/api/sessao";
import { Marca } from "@/components/marca";
import { BotaoTema } from "@/components/ui/tema";
import { SoNoNavegador } from "./tela-do-painel";

const itens = [
  { href: "/painel", rotulo: "Início", icone: "M3 10.5 12 3l9 7.5V20a1 1 0 0 1-1 1h-5v-6H9v6H4a1 1 0 0 1-1-1v-9.5Z" },
  { href: "/painel/agenda", rotulo: "Agenda", icone: "M8 2v4M16 2v4M3 10h18M5 4h14a2 2 0 0 1 2 2v14a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2V6a2 2 0 0 1 2-2Z" },
  { href: "/painel/clientes", rotulo: "Clientes", icone: "M16 19v-1a4 4 0 0 0-4-4H6a4 4 0 0 0-4 4v1M9 10a3 3 0 1 0 0-6 3 3 0 0 0 0 6Zm13 9v-1a4 4 0 0 0-3-3.9M16 4.1a3 3 0 0 1 0 5.8" },
  { href: "/painel/servicos", rotulo: "Serviços", icone: "M20 7h-9M14 17H5M17 20a3 3 0 1 0 0-6 3 3 0 0 0 0 6ZM7 10a3 3 0 1 0 0-6 3 3 0 0 0 0 6Z" },
  { href: "/painel/profissionais", rotulo: "Profissionais", icone: "M19 21v-2a4 4 0 0 0-4-4H9a4 4 0 0 0-4 4v2M12 11a4 4 0 1 0 0-8 4 4 0 0 0 0 8Z" },
];

/** Só o dono vê (a API também recusa a recepção: esconder aqui é só para não oferecer o que não funciona). */
const itensDoDono = [
  { href: "/painel/equipe", rotulo: "Equipe", icone: "M16 21v-2a4 4 0 0 0-4-4H6a4 4 0 0 0-4 4v2M9 11a4 4 0 1 0 0-8 4 4 0 0 0 0 8Zm8 0 2 2 4-4" },
  { href: "/painel/configuracoes", rotulo: "Configurações", icone: "M12 15a3 3 0 1 0 0-6 3 3 0 0 0 0 6ZM19.4 15a1.7 1.7 0 0 0 .3 1.8l.1.1a2 2 0 1 1-2.8 2.8l-.1-.1a1.7 1.7 0 0 0-1.8-.3 1.7 1.7 0 0 0-1 1.5V21a2 2 0 1 1-4 0v-.1a1.7 1.7 0 0 0-1.1-1.5 1.7 1.7 0 0 0-1.8.3l-.1.1a2 2 0 1 1-2.8-2.8l.1-.1a1.7 1.7 0 0 0 .3-1.8 1.7 1.7 0 0 0-1.5-1H3a2 2 0 1 1 0-4h.1a1.7 1.7 0 0 0 1.5-1.1 1.7 1.7 0 0 0-.3-1.8l-.1-.1a2 2 0 1 1 2.8-2.8l.1.1a1.7 1.7 0 0 0 1.8.3H9a1.7 1.7 0 0 0 1-1.5V3a2 2 0 1 1 4 0v.1a1.7 1.7 0 0 0 1 1.5 1.7 1.7 0 0 0 1.8-.3l.1-.1a2 2 0 1 1 2.8 2.8l-.1.1a1.7 1.7 0 0 0-.3 1.8V9a1.7 1.7 0 0 0 1.5 1H21a2 2 0 1 1 0 4h-.1a1.7 1.7 0 0 0-1.5 1Z" },
];

function Icone({ d }: { d: string }) {
  return (
    <svg viewBox="0 0 24 24" className="size-5 shrink-0" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
      <path d={d} />
    </svg>
  );
}

function Navegacao({ aoNavegar }: { aoNavegar?: () => void }) {
  return (
    <Suspense fallback={<ListaNavegacao caminho={null} aoNavegar={aoNavegar} />}>
      <NavegacaoComCaminho aoNavegar={aoNavegar} />
    </Suspense>
  );
}

function NavegacaoComCaminho({ aoNavegar }: { aoNavegar?: () => void }) {
  return <ListaNavegacao caminho={usePathname()} aoNavegar={aoNavegar} />;
}

function ListaNavegacao({ caminho, aoNavegar }: { caminho: string | null; aoNavegar?: () => void }) {
  const { estado } = useSessao();
  const dono = estado.status === "ativa" && estado.usuario.papel === "Dono";
  return (
    <nav aria-label="Principal" className="space-y-1">
      {(dono ? [...itens, ...itensDoDono] : itens).map((item) => {
        const atual = item.href === "/painel" ? caminho === "/painel" : !!caminho?.startsWith(item.href);
        return (
          <Link
            key={item.href}
            href={item.href}
            onNavigate={aoNavegar}
            aria-current={atual ? "page" : undefined}
            className={`flex items-center gap-3 rounded-lg px-3 py-2 text-sm font-medium transition-colors ${
              atual ? "bg-marca-50 text-marca-800" : "text-stone-700 hover:bg-stone-100"
            }`}
          >
            <Icone d={item.icone} />
            {item.rotulo}
          </Link>
        );
      })}
    </nav>
  );
}

function Usuario({ aoNavegar }: { aoNavegar?: () => void }) {
  return (
    <Suspense fallback={<div className="h-20 border-t border-stone-200" />}>
      <SoNoNavegador>
        <DadosUsuario aoNavegar={aoNavegar} />
      </SoNoNavegador>
    </Suspense>
  );
}

function DadosUsuario({ aoNavegar }: { aoNavegar?: () => void }) {
  const { estado, sair } = useSessao();
  const [saindo, setSaindo] = useState(false);
  if (estado.status !== "ativa") return <div className="h-20 border-t border-stone-200" />;
  const usuario = estado.usuario;
  return (
    <div className="border-t border-stone-200 pt-4">
      <p className="truncate text-sm font-semibold text-stone-900">{usuario.empresa.nome}</p>
      <p className="truncate text-sm text-stone-600">
        {usuario.nome} · {usuario.papel === "Dono" ? "Dono" : "Recepção"}
      </p>
      <div className="mt-3 flex items-center gap-4">
        <Link href="/painel/conta" onNavigate={aoNavegar} className="text-sm font-medium text-stone-600 hover:text-stone-900">
          Minha conta
        </Link>
        <button
          type="button"
          disabled={saindo}
          onClick={() => {
            setSaindo(true);
            void sair();
          }}
          className="text-sm font-medium text-stone-600 hover:text-stone-900 disabled:opacity-60"
        >
          {saindo ? "Saindo…" : "Sair"}
        </button>
        <BotaoTema className="-my-2 ml-auto" />
      </div>
    </div>
  );
}

export function Moldura({ children }: { children: ReactNode }) {
  const [menuAberto, setMenuAberto] = useState(false);
  // A gaveta fecha se a tela for escondida pela navegação.
  useLayoutEffect(() => () => setMenuAberto(false), []);

  return (
    <div className="flex min-h-full flex-1">
      {/* Menu lateral (telas largas) */}
      <aside className="sticky top-0 hidden h-dvh w-64 shrink-0 flex-col justify-between border-r border-stone-200 bg-superficie p-4 lg:flex">
        <div className="space-y-6">
          <Marca href="/painel" className="px-2" />
          <Navegacao />
        </div>
        <Usuario />
      </aside>

      {/* Barra superior + gaveta (celular) */}
      <div className="flex min-w-0 flex-1 flex-col">
        <header className="sticky top-0 z-30 flex items-center justify-between border-b border-stone-200 bg-superficie px-4 py-3 lg:hidden">
          <Marca href="/painel" />
          <div className="flex items-center gap-1">
          <BotaoTema />
          <button
            type="button"
            onClick={() => setMenuAberto(true)}
            className="rounded-lg p-2 text-stone-700 hover:bg-stone-100"
            aria-label="Abrir menu"
            aria-expanded={menuAberto}
          >
            <Icone d="M4 6h16M4 12h16M4 18h16" />
          </button>
          </div>
        </header>

        {menuAberto && (
          <div className="fixed inset-0 z-40 lg:hidden" role="dialog" aria-modal="true" aria-label="Menu">
            <button type="button" className="absolute inset-0 bg-black/40" aria-label="Fechar menu" onClick={() => setMenuAberto(false)} />
            <div
              className="absolute inset-y-0 left-0 flex w-72 max-w-[85%] flex-col justify-between bg-superficie p-4 shadow-xl"
              onKeyDown={(e) => e.key === "Escape" && setMenuAberto(false)}
            >
              <div className="space-y-6">
                <Marca href="/painel" className="px-2" />
                <Navegacao aoNavegar={() => setMenuAberto(false)} />
              </div>
              <Usuario aoNavegar={() => setMenuAberto(false)} />
            </div>
          </div>
        )}

        <main className="mx-auto w-full max-w-6xl flex-1 px-4 py-6 sm:px-6 lg:px-8 lg:py-8">{children}</main>
      </div>
    </div>
  );
}
