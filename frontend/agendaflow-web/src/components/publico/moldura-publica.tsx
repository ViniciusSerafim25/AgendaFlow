import type { ReactNode } from "react";
import type { PaginaPublica } from "@/lib/api/tipos";
import { formatarTelefone, soDigitos } from "@/lib/formatos";
import { BotaoTema } from "@/components/ui/tema";

/** Cabeçalho com os dados da empresa e o conteúdo centralizado, pensado primeiro para o celular. */
export function MolduraPublica({ pagina, children }: { pagina: PaginaPublica; children: ReactNode }) {
  return (
    <div className="flex min-h-full flex-1 flex-col bg-stone-50">
      <header className="border-b border-stone-200 bg-superficie">
        <div className="relative mx-auto max-w-2xl px-4 py-6">
          <BotaoTema className="absolute right-2 top-4" />
          <h1 className="pr-10 text-2xl font-semibold tracking-tight text-stone-900">{pagina.nome}</h1>
          <div className="mt-1 flex flex-wrap gap-x-4 gap-y-1 text-sm text-stone-600">
            {pagina.endereco && <span>{pagina.endereco}</span>}
            {pagina.telefone && (
              <a href={`tel:${soDigitos(pagina.telefone)}`} className="text-marca-700 underline-offset-2 hover:underline">
                {formatarTelefone(pagina.telefone)}
              </a>
            )}
          </div>
        </div>
      </header>
      <main className="mx-auto w-full max-w-2xl flex-1 px-4 py-6">{children}</main>
      <footer className="py-6 text-center text-xs text-stone-400">Agendamento online por AgendaFlow</footer>
    </div>
  );
}

export function CarregandoPublico() {
  return (
    <div className="mx-auto w-full max-w-2xl space-y-4 px-4 py-6" aria-busy="true" aria-label="Carregando">
      <div className="h-8 w-2/3 animate-pulse rounded-lg bg-stone-200" />
      {Array.from({ length: 3 }, (_, i) => <div key={i} className="h-20 animate-pulse rounded-xl bg-stone-200/70" />)}
    </div>
  );
}
