"use client";

import { useSyncExternalStore } from "react";
import { CHAVE_TEMA } from "@/lib/tema";

const EVENTO = "agendaflow:tema";
const SISTEMA_ESCURO = "(prefers-color-scheme: dark)";

function lerEscolha(): string | null {
  try {
    return localStorage.getItem(CHAVE_TEMA);
  } catch {
    return null;
  }
}

/** Põe ou tira a classe .dark do <html> conforme a escolha (ou o aparelho) e avisa os botões. */
function aplicar() {
  const escolha = lerEscolha();
  const escuro = escolha === "escuro" || (escolha !== "claro" && window.matchMedia(SISTEMA_ESCURO).matches);
  document.documentElement.classList.toggle("dark", escuro);
  window.dispatchEvent(new Event(EVENTO));
}

function assinar(aoMudar: () => void) {
  const sistema = window.matchMedia(SISTEMA_ESCURO);
  // Mudou o tema do aparelho, ou a escolha em outra aba.
  sistema.addEventListener("change", aplicar);
  window.addEventListener("storage", aplicar);
  window.addEventListener(EVENTO, aoMudar);
  return () => {
    sistema.removeEventListener("change", aplicar);
    window.removeEventListener("storage", aplicar);
    window.removeEventListener(EVENTO, aoMudar);
  };
}

const escuroAgora = () => document.documentElement.classList.contains("dark");

/** Botão sol/lua: troca entre claro e escuro e guarda a escolha neste navegador. */
export function BotaoTema({ className = "" }: { className?: string }) {
  // No servidor não dá para saber o tema: até hidratar, mostra só o espaço do botão.
  const escuro = useSyncExternalStore(assinar, escuroAgora, () => null);
  const rotulo = escuro ? "Usar tema claro" : "Usar tema escuro";
  return (
    <button
      type="button"
      onClick={() => {
        try {
          localStorage.setItem(CHAVE_TEMA, escuro ? "claro" : "escuro");
        } catch {
          // navegador sem armazenamento: vale só até recarregar
          document.documentElement.classList.toggle("dark", !escuro);
        }
        aplicar();
      }}
      aria-label={escuro === null ? "Trocar tema" : rotulo}
      title={escuro === null ? "Trocar tema" : rotulo}
      className={`rounded-lg p-2 text-stone-600 transition-colors hover:bg-stone-100 hover:text-stone-900 ${className}`}
    >
      <svg viewBox="0 0 24 24" className="size-5" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
        {escuro === null ? null : escuro ? (
          // Sol
          <>
            <circle cx="12" cy="12" r="4" />
            <path d="M12 2v2M12 20v2M4.9 4.9l1.4 1.4M17.7 17.7l1.4 1.4M2 12h2M20 12h2M4.9 19.1l1.4-1.4M17.7 6.3l1.4-1.4" />
          </>
        ) : (
          // Lua
          <path d="M20.5 14.5A8.5 8.5 0 0 1 9.5 3.5a8.5 8.5 0 1 0 11 11Z" />
        )}
      </svg>
    </button>
  );
}
