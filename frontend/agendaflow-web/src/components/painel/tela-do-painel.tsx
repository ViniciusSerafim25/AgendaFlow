"use client";

import { Suspense, use, type ReactNode } from "react";
import { browser } from "react-dom";
import { CarregandoPainel, GuardaSessao } from "./guarda";

/** Renderiza só no navegador: no servidor, suspende e o <Suspense> acima mostra o fallback. */
export function SoNoNavegador({ children }: { children: ReactNode }) {
  use(browser("Depende da sessão (token de acesso), que existe só no navegador."));
  return children;
}

/**
 * Envolve cada tela do painel: espera o navegador e a sessão. A proteção fica na página, não no layout,
 * porque o layout precisa sempre renderizar as telas para o Next validar a navegação instantânea.
 */
export function TelaDoPainel({ children }: { children: ReactNode }) {
  return (
    <Suspense fallback={<CarregandoPainel />}>
      <SoNoNavegador>
        <GuardaSessao>{children}</GuardaSessao>
      </SoNoNavegador>
    </Suspense>
  );
}
