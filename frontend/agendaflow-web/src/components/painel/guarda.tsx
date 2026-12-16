"use client";

import { useRouter } from "next/navigation";
import { use, useEffect, type ReactNode } from "react";
import { useSessao } from "@/lib/api/sessao";
import { Girando } from "@/components/ui/botao";

/** Promessa já resolvida, marcada como tal para o use() não suspender nela. */
const PRONTA = Object.assign(Promise.resolve(), { status: "fulfilled" as const, value: undefined });

/**
 * Só mostra a tela com sessão ativa. Ao abrir (ou recarregar), recupera a sessão pelo cookie de renovação,
 * suspendendo até saber; sem sessão, manda para o login lembrando a tela pedida.
 */
export function GuardaSessao({ children }: { children: ReactNode }) {
  const { estado, garantir } = useSessao();
  const router = useRouter();

  // use() sempre chamado (o React exige a mesma sequência a cada renderização): com a verificação
  // pendente enquanto não sabe da sessão, ou com uma promessa já resolvida depois.
  use(estado.status === "desconhecida" ? garantir() : PRONTA);

  useEffect(() => {
    if (estado.status === "ausente") {
      const volta = window.location.pathname + window.location.search;
      router.replace(`/entrar?volta=${encodeURIComponent(volta)}`);
    }
  }, [estado.status, router]);

  if (estado.status !== "ativa") return <CarregandoPainel />;
  return children;
}

export function CarregandoPainel() {
  return (
    <div className="flex min-h-60 flex-1 items-center justify-center text-stone-500" aria-busy="true">
      <Girando className="size-6" />
      <span className="sr-only">Carregando</span>
    </div>
  );
}
