import type { ReactNode } from "react";
import { mensagemDoErro } from "@/lib/api/cliente";
import { Botao } from "./botao";

/** Linhas cinzas no lugar da lista enquanto carrega. */
export function Carregando({ linhas = 4 }: { linhas?: number }) {
  return (
    <div className="space-y-3 p-4" aria-busy="true" aria-label="Carregando">
      {Array.from({ length: linhas }, (_, i) => (
        <div key={i} className="h-10 animate-pulse rounded-lg bg-stone-200/70" />
      ))}
    </div>
  );
}

export function Vazio({ titulo, children }: { titulo: string; children?: ReactNode }) {
  return (
    <div className="px-6 py-12 text-center">
      <p className="font-medium text-stone-800">{titulo}</p>
      {children && <div className="mt-1 text-sm text-stone-600">{children}</div>}
    </div>
  );
}

export function ErroAoCarregar({ erro, tentarDeNovo }: { erro: unknown; tentarDeNovo: () => void }) {
  return (
    <div role="alert" className="px-6 py-12 text-center">
      <p className="font-medium text-stone-800">Não foi possível carregar.</p>
      <p className="mt-1 text-sm text-stone-600">{mensagemDoErro(erro)}</p>
      <Botao variante="secundario" tamanho="sm" className="mt-4" onClick={tentarDeNovo}>Tentar de novo</Botao>
    </div>
  );
}

export function Selo({ ativo, children }: { ativo: boolean; children: ReactNode }) {
  return (
    <span className={`inline-flex items-center rounded-full px-2 py-0.5 text-xs font-medium ${
      ativo ? "bg-marca-50 text-marca-800 ring-1 ring-marca-200" : "bg-stone-100 text-stone-600 ring-1 ring-stone-200"
    }`}>
      {children}
    </span>
  );
}

/** Título da tela com descrição e ações à direita. */
export function CabecalhoPagina({ titulo, descricao, children }: { titulo: string; descricao?: string; children?: ReactNode }) {
  return (
    <div className="mb-6 flex flex-col gap-4 sm:flex-row sm:items-end sm:justify-between">
      <div>
        <h1 className="text-2xl font-semibold tracking-tight text-stone-900">{titulo}</h1>
        {descricao && <p className="mt-1 text-sm text-stone-600">{descricao}</p>}
      </div>
      {children && <div className="flex flex-wrap gap-2">{children}</div>}
    </div>
  );
}

export function Cartao({ children, className = "" }: { children: ReactNode; className?: string }) {
  return <div className={`rounded-xl border border-stone-200 bg-superficie shadow-sm ${className}`}>{children}</div>;
}
