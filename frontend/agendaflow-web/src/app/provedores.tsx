"use client";

import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { useState, type ReactNode } from "react";
import { ErroApi } from "@/lib/api/cliente";
import { ProvedorSessao } from "@/lib/api/sessao";
import { ProvedorAvisos } from "@/components/ui/avisos";

export function Provedores({ children }: { children: ReactNode }) {
  const [consultas] = useState(
    () =>
      new QueryClient({
        defaultOptions: {
          queries: {
            staleTime: 30_000,
            // Erro de regra/permissão não melhora tentando de novo; só falha de rede/servidor.
            retry: (tentativas, erro) => tentativas < 2 && !(erro instanceof ErroApi && erro.status < 500),
          },
        },
      }),
  );
  return (
    <QueryClientProvider client={consultas}>
      <ProvedorAvisos>
        <ProvedorSessao>{children}</ProvedorSessao>
      </ProvedorAvisos>
    </QueryClientProvider>
  );
}
